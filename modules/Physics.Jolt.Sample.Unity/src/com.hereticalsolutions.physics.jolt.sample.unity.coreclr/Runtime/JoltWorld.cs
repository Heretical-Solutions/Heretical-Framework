using System;
using System.Collections.Generic;
using System.Reflection;
using JoltPhysicsSharp;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;
using JVector3 = System.Numerics.Vector3;
using JMatrix4x4 = System.Numerics.Matrix4x4;
using UVector3 = UnityEngine.Vector3;
using JShape = JoltPhysicsSharp.Shape;

namespace Heretical.Jolt
{
    public enum JoltObjectLayer : uint
    {
        NonDynamic = 0,
        Static = 1,
        Dynamic = 2,
    }

    public struct JoltContact
    {
        public JoltBody Self;
        public JoltBody Other;
        public UVector3 WorldNormal;
        public float PenetrationDepth;
        public UVector3[] ContactPoints;
        public bool IsSensor;
        public float CombinedFriction;
        public float CombinedRestitution;
    }

    public interface IJoltContactListener
    {
        void OnJoltContactAdded(in JoltContact contact);
        void OnJoltContactRemoved(in JoltContact contact);
    }

    public static class JoltLayerExtensions
    {
        public static ObjectLayer ToJolt(this JoltObjectLayer l)
        {
            switch (l)
            {
                case JoltObjectLayer.Static: return JoltWorld.LayerStatic;
                case JoltObjectLayer.Dynamic: return JoltWorld.LayerDynamic;
                default: return JoltWorld.LayerNonDynamic;
            }
        }
    }

    [DefaultExecutionOrder(-1000)]
[NoAutoStaticsCleanup]
    public sealed class JoltWorld : MonoBehaviour
    {
        public const uint NumObjectLayers = 3;
        public const uint NumBroadPhaseLayers = 2;

        public static readonly ObjectLayer LayerNonDynamic = new ObjectLayer(0);
        public static readonly ObjectLayer LayerStatic = new ObjectLayer(1);
        public static readonly ObjectLayer LayerDynamic = new ObjectLayer(2);
        public static readonly BroadPhaseLayer BroadStatic = new BroadPhaseLayer(0);
        public static readonly BroadPhaseLayer BroadDynamic = new BroadPhaseLayer(1);

        public static JoltWorld Instance { get; private set; }
        public static bool IsInitialized { get; private set; }
        public static int TotalTicks { get; private set; }

        public PhysicsSystem System { get; private set; }
        public BodyInterface Bodies { get; private set; }
        public BodyLockInterface BodyLocks { get; private set; }
        public NarrowPhaseQuery NarrowPhase { get; private set; }
        public JobSystem Jobs { get; private set; }

        public UVector3 Gravity = new UVector3(0f, -9.81f, 0f);
        public int CollisionSteps = 1;
        public int MaxBodies = 8192;
        public int MaxBodyPairs = 65536;
        public int MaxContactConstraints = 16384;

        public bool DrawDebugShapes;
        public bool DrawConstraintLimits = true;
        public bool DrawConstraintFrames;

        ObjectLayerPairFilterTable pairFilter;
        BroadPhaseLayerInterfaceTable bpInterface;
        ObjectVsBroadPhaseLayerFilterTable objVsBroadPhase;
        JoltGizmoRenderer gizmoRenderer;

        readonly Dictionary<uint, JoltBody> bodyMap = new Dictionary<uint, JoltBody>();
        readonly List<JoltBody> syncOrder = new List<JoltBody>();
        readonly List<JoltJoint> pendingJoints = new List<JoltJoint>();
        readonly List<IJoltCharacter> characters = new List<IJoltCharacter>();

        bool broadPhaseDirty;
        bool loggedError;

        // Contacts are POLLED on the main thread (see FixedUpdate -> PollContacts), never
        // received from the PhysicsSystem's native contact/activation listeners. Those
        // listeners are invoked on Jolt's job-worker threads, and crossing from an
        // unattached native thread into CoreCLR hard-crashes the Unity editor host
        // (SIGSEGV in libcoreclr, null addr, on a pthread). The listeners are nulled in
        // Awake so no managed code ever runs on a worker thread; the job pool itself is
        // untouched and still solves in parallel.
        readonly Dictionary<ulong, ContactSnap> prevContacts = new Dictionary<ulong, ContactSnap>();
        readonly Dictionary<ulong, ContactSnap> curContacts = new Dictionary<ulong, ContactSnap>();
        readonly List<CollideShapeResult> collideScratch = new List<CollideShapeResult>(64);
        readonly List<JoltBody> moverScratch = new List<JoltBody>(256);

        struct ContactSnap
        {
            public JoltBody A;
            public JoltBody B;
            public JVector3 Normal;
            public float Depth;
            public JVector3 Point;
            public bool IsSensor;
        }

        static MethodInfo setContactListener;
        static MethodInfo setActivationListener;

        static int initRefCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            IsInitialized = false;
            initRefCount = 0;
            TotalTicks = 0;
        }

        public static JoltWorld Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("JoltPhysicsWorld");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<JoltWorld>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            JoltNative.EnsureLoaded();
            if (!JoltNative.IsLoaded)
            {
                Debug.LogError("[Jolt] World not initialised: native joltc library not found.");
                enabled = false;
                return;
            }

            if (!Foundation.Init(false))
            {
                Debug.LogError("[Jolt] Foundation.Init(false) failed.");
                enabled = false;
                return;
            }
            initRefCount++;
            Foundation.SetAssertFailureHandler(AssertHandler);

            pairFilter = new ObjectLayerPairFilterTable(NumObjectLayers);
            pairFilter.EnableCollision(LayerNonDynamic, LayerNonDynamic);
            pairFilter.EnableCollision(LayerDynamic, LayerNonDynamic);
            pairFilter.EnableCollision(LayerDynamic, LayerDynamic);
            pairFilter.DisableCollision(LayerStatic, LayerStatic);
            pairFilter.DisableCollision(LayerStatic, LayerNonDynamic);
            pairFilter.DisableCollision(LayerStatic, LayerDynamic);

            bpInterface = new BroadPhaseLayerInterfaceTable(NumObjectLayers, NumBroadPhaseLayers);
            bpInterface.MapObjectToBroadPhaseLayer(LayerNonDynamic, BroadStatic);
            bpInterface.MapObjectToBroadPhaseLayer(LayerStatic, BroadStatic);
            bpInterface.MapObjectToBroadPhaseLayer(LayerDynamic, BroadDynamic);

            objVsBroadPhase = new ObjectVsBroadPhaseLayerFilterTable(bpInterface, NumBroadPhaseLayers, pairFilter, NumObjectLayers);

            System = new PhysicsSystem(new PhysicsSystemSettings
            {
                MaxBodies = MaxBodies,
                NumBodyMutexes = 0,
                MaxBodyPairs = MaxBodyPairs,
                MaxContactConstraints = MaxContactConstraints,
                ObjectLayerPairFilter = pairFilter,
                BroadPhaseLayerInterface = bpInterface,
                ObjectVsBroadPhaseLayerFilter = objVsBroadPhase,
            });

            Bodies = System.BodyInterface;
            BodyLocks = System.BodyLockInterface;
            NarrowPhase = System.NarrowPhaseQuery;

            Jobs = new JobSystemThreadPool(new JobSystemThreadPoolConfig
            {
                maxJobs = Foundation.MaxPhysicsJobs,
                maxBarriers = Foundation.MaxPhysicsBarriers,
                numThreads = Math.Max(1, SystemInfo.processorCount - 1),
            });

            System.Gravity = Gravity.ToJolt();

            if (!NeutralizeWorkerListeners(System))
            {
                Debug.LogError("[Jolt] Could not detach the native contact/activation listeners. " +
                               "Worker-thread callbacks into CoreCLR will crash the editor. Aborting world init.");
                enabled = false;
                return;
            }

            // The PhysicsSystem constructor re-pointed the native proc globals at the managed
            // statics' inline storage (pinned only during that call). Re-point them at pinned
            // boxes before anything can compact the heap out from under them.
            if (!JoltNative.StabilizeProcGlobals())
            {
                Debug.LogError("[Jolt] Could not pin the native proc globals; aborting world init to avoid a relocating-heap crash.");
                enabled = false;
                return;
            }

            gizmoRenderer = new JoltGizmoRenderer(32768);
            IsInitialized = true;
            Debug.Log("[Jolt] World ready. cores=" + SystemInfo.processorCount +
                      " jobThreads=" + Mathf.Max(1, SystemInfo.processorCount - 1) +
                      " maxBodies=" + System.MaxBodies + " (contacts polled on main thread, workers detached from managed code)");
        }

        static bool AssertHandler(string expression, string message, string file, uint line)
        {
            Debug.LogError("[Jolt ASSERT] " + message + " @ " + file + ":" + line);
            return true;
        }

        static bool NeutralizeWorkerListeners(PhysicsSystem system)
        {
            try
            {
                if (setContactListener == null || setActivationListener == null)
                {
                    var api = typeof(Foundation).Assembly.GetType("JoltPhysicsSharp.JoltApi", throwOnError: true);
                    setContactListener = api.GetMethod("JPH_PhysicsSystem_SetContactListener", BindingFlags.Public | BindingFlags.Static);
                    setActivationListener = api.GetMethod("JPH_PhysicsSystem_SetBodyActivationListener", BindingFlags.Public | BindingFlags.Static);
                    if (setContactListener == null || setActivationListener == null) return false;
                }

                setContactListener.Invoke(null, new object[] { system.Handle, (nint)0 });
                setActivationListener.Invoke(null, new object[] { system.Handle, (nint)0 });
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[Jolt] Listener detach threw: " + e.Message);
                return false;
            }
        }

        public void Register(JoltBody body)
        {
            bodyMap[body.JoltBodyHandle.ID.ID] = body;
            if (!syncOrder.Contains(body)) syncOrder.Add(body);
            broadPhaseDirty = true;
        }

        public void Unregister(JoltBody body)
        {
            if (body.HasJoltBody) bodyMap.Remove(body.JoltBodyHandle.ID.ID);
            syncOrder.Remove(body);
            for (int i = 0; i < pendingJoints.Count; i++) pendingJoints[i].InvalidateBodyReferences();
        }

        public void RegisterJoint(JoltJoint joint)
        {
            if (!pendingJoints.Contains(joint)) pendingJoints.Add(joint);
        }

        public void UnregisterJoint(JoltJoint joint)
        {
            pendingJoints.Remove(joint);
            joint.RemoveConstraint();
        }

        public void RegisterCharacter(IJoltCharacter c)
        {
            if (!characters.Contains(c)) characters.Add(c);
        }

        public void UnregisterCharacter(IJoltCharacter c) => characters.Remove(c);

        public bool TryGetBody(uint id, out JoltBody body) => bodyMap.TryGetValue(id, out body);

        public static long RenderDebugCrossing()
        {
            var w = Instance;
            if (w == null || !IsInitialized || w.gizmoRenderer == null) return -1;
            w.gizmoRenderer.Clear();
            var ds = new DrawSettings
            {
                DrawShape = Bool8.True,
                DrawShapeWireframe = Bool8.True,
                DrawShapeColor = ShapeColor.MotionTypeColor,
                DrawCenterOfMassTransform = Bool8.True,
                DrawBoundingBox = Bool8.False,
                DrawVelocity = Bool8.False,
            };
            w.System.DrawBodies(ds, w.gizmoRenderer, null);
            w.System.DrawConstraints(w.gizmoRenderer);
            w.System.DrawConstraintLimits(w.gizmoRenderer);
            w.System.DrawConstraintReferenceFrame(w.gizmoRenderer);
            return w.gizmoRenderer.PrimCount;
        }

        void FixedUpdate()
        {
            if (!IsInitialized || System == null) return;

            if (broadPhaseDirty)
            {
                System.OptimizeBroadPhase();
                broadPhaseDirty = false;
            }

            System.Gravity = Gravity.ToJolt();

            TotalTicks++;
            var err = System.Update(Time.fixedDeltaTime, Mathf.Clamp(CollisionSteps, 1, 8), Jobs);
            if (err != PhysicsUpdateError.None && !loggedError)
            {
                loggedError = true;
                Debug.LogWarning("[Jolt] Update returned " + err + ". Increase MaxBodyPairs / MaxContactConstraints.");
            }

            for (int i = 0; i < syncOrder.Count; i++) syncOrder[i].SyncFromJolt();
            for (int i = 0; i < characters.Count; i++) characters[i].JoltCharacterUpdate(Time.fixedDeltaTime);
            for (int i = pendingJoints.Count - 1; i >= 0; i--) pendingJoints[i].TryRealize();

            PollContacts();
        }

        void PollContacts()
        {
            moverScratch.Clear();
            for (int i = 0; i < syncOrder.Count; i++)
            {
                var b = syncOrder[i];
                if (b != null && b.HasJoltBody &&
                    (b.motionType == MotionType.Dynamic || b.motionType == MotionType.Kinematic))
                {
                    moverScratch.Add(b);
                }
            }
            if (moverScratch.Count == 0)
            {
                if (prevContacts.Count > 0) FlushRemoved();
                return;
            }

            curContacts.Clear();
            for (int i = 0; i < moverScratch.Count; i++)
            {
                var self = moverScratch[i];
                var id = self.JoltBodyHandle.ID;

                JShape shape;
                JMatrix4x4 com;
                var lk = new BodyLockRead();
                BodyLocks.LockRead(id, out lk);
                if (!lk.Succeeded) continue;
                shape = lk.Body.Shape;
                com = lk.Body.GetCenterOfMassTransform();
                BodyLocks.UnlockRead(lk);

                collideScratch.Clear();
                NarrowPhase.CollideShape(shape, JVector3.One, com, JVector3.Zero, CollisionCollectorType.AllHit, collideScratch);

                for (int c = 0; c < collideScratch.Count; c++)
                {
                    var r = collideScratch[c];
                    if (!r.BodyID2.IsValid || r.BodyID2.ID == id.ID) continue;
                    if (!bodyMap.TryGetValue(r.BodyID2.ID, out var other) || other == null) continue;

                    uint lo = Math.Min(id.ID, r.BodyID2.ID);
                    uint hi = Math.Max(id.ID, r.BodyID2.ID);
                    ulong key = ((ulong)lo << 32) | hi;
                    if (curContacts.ContainsKey(key)) continue;

                    curContacts[key] = new ContactSnap
                    {
                        A = self,
                        B = other,
                        Normal = r.PenetrationAxis,
                        Depth = r.PenetrationDepth,
                        Point = r.ContactPointOn2,
                        IsSensor = self.isSensor || other.isSensor,
                    };
                }
            }

            foreach (var kv in curContacts)
            {
                if (prevContacts.ContainsKey(kv.Key)) continue;
                var contact = ToJoltContact(kv.Value, kv.Value.A, kv.Value.B);
                Dispatch(kv.Value.A, in contact, true);
                Dispatch(kv.Value.B, in contact, true);
            }

            foreach (var kv in prevContacts)
            {
                if (curContacts.ContainsKey(kv.Key)) continue;
                var contact = ToJoltContact(kv.Value, kv.Value.A, kv.Value.B);
                Dispatch(kv.Value.A, in contact, false);
                Dispatch(kv.Value.B, in contact, false);
            }

            prevContacts.Clear();
            foreach (var kv in curContacts) prevContacts[kv.Key] = kv.Value;
        }

        void FlushRemoved()
        {
            foreach (var kv in prevContacts)
            {
                var contact = ToJoltContact(kv.Value, kv.Value.A, kv.Value.B);
                Dispatch(kv.Value.A, in contact, false);
                Dispatch(kv.Value.B, in contact, false);
            }
            prevContacts.Clear();
        }

        static JoltContact ToJoltContact(in ContactSnap snap, JoltBody self, JoltBody other)
        {
            bool selfIsA = ReferenceEquals(self, snap.A);
            var normal = selfIsA ? snap.Normal : -snap.Normal;
            return new JoltContact
            {
                Self = self,
                Other = other,
                WorldNormal = normal.ToUnity(),
                PenetrationDepth = snap.Depth,
                ContactPoints = new[] { snap.Point.ToUnity() },
                IsSensor = snap.IsSensor,
                CombinedFriction = 0f,
                CombinedRestitution = 0f,
            };
        }

        static void Dispatch(JoltBody target, in JoltContact c, bool added)
        {
            if (target == null) return;
            var all = target.GetComponents<Component>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is IJoltContactListener l)
                {
                    if (added) l.OnJoltContactAdded(in c);
                    else l.OnJoltContactRemoved(in c);
                }
            }
        }

        void OnDrawGizmos()
        {
            if (!IsInitialized || System == null || gizmoRenderer == null) return;
            if (!DrawDebugShapes && !DrawConstraintLimits && !DrawConstraintFrames) return;

            gizmoRenderer.Clear();

            if (DrawDebugShapes)
            {
                var ds = new DrawSettings
                {
                    DrawShape = Bool8.True,
                    DrawShapeWireframe = Bool8.True,
                    DrawShapeColor = ShapeColor.MotionTypeColor,
                    DrawCenterOfMassTransform = Bool8.True,
                    DrawBoundingBox = Bool8.False,
                    DrawVelocity = Bool8.False,
                };
                System.DrawBodies(ds, gizmoRenderer, null);
            }

            if (DrawConstraintLimits)
            {
                System.DrawConstraints(gizmoRenderer);
                System.DrawConstraintLimits(gizmoRenderer);
            }

            if (DrawConstraintFrames) System.DrawConstraintReferenceFrame(gizmoRenderer);

            gizmoRenderer.Render();
        }

        void OnDestroy()
        {
            if (ReferenceEquals(Instance, this)) Instance = null;
            if (!IsInitialized) return;

            for (int i = characters.Count - 1; i >= 0; i--) characters[i].DestroyJoltCharacter();
            for (int i = pendingJoints.Count - 1; i >= 0; i--) pendingJoints[i].RemoveConstraint();
            for (int i = syncOrder.Count - 1; i >= 0; i--) syncOrder[i].DestroyJoltBody();

            syncOrder.Clear();
            bodyMap.Clear();
            pendingJoints.Clear();
            characters.Clear();
            prevContacts.Clear();
            curContacts.Clear();

            gizmoRenderer?.Dispose();
            gizmoRenderer = null;

            Jobs?.Dispose();
            Jobs = null;
            System?.Dispose();
            System = null;

            objVsBroadPhase?.Dispose();
            objVsBroadPhase = null;
            pairFilter?.Dispose();
            pairFilter = null;
            bpInterface?.Dispose();
            bpInterface = null;

            initRefCount--;
            if (initRefCount <= 0)
            {
                initRefCount = 0;
                Foundation.Shutdown();
            }

            IsInitialized = false;
        }
    }

    public interface IJoltCharacter
    {
        void JoltCharacterUpdate(float deltaTime);
        void DestroyJoltCharacter();
    }

    sealed class JoltGizmoRenderer : DebugRenderer
    {
        readonly UVector3[] segs;
        readonly Color[] cols;
        readonly int capacity;
        int count;

        public JoltGizmoRenderer(int capacity)
        {
            this.capacity = capacity;
            segs = new UVector3[capacity * 2];
            cols = new Color[capacity * 2];
        }

        public void Clear() => count = 0;
        public int PrimCount => count;

        protected override void DrawLine(JVector3 from, JVector3 to, JoltColor color) => Push(from.ToUnity(), to.ToUnity(), color);

        protected override void DrawTriangle(JVector3 v1, JVector3 v2, JVector3 v3, JoltColor color, CastShadow castShadow = CastShadow.On)
        {
            Push(v1.ToUnity(), v2.ToUnity(), color);
            Push(v2.ToUnity(), v3.ToUnity(), color);
            Push(v3.ToUnity(), v1.ToUnity(), color);
        }

        protected override void DrawText3D(JVector3 position, string text, JoltColor color, float height = 0.5f) { }

        void Push(UVector3 a, UVector3 b, JoltColor c)
        {
            if (count >= capacity) return;
            segs[count * 2] = a;
            segs[count * 2 + 1] = b;
            var col = new Color(c.R / 255f, c.G / 255f, c.B / 255f, 1f);
            cols[count * 2] = col;
            cols[count * 2 + 1] = col;
            count++;
        }

        public void Render()
        {
            var prev = Gizmos.color;
            for (int i = 0; i < count; i++)
            {
                Gizmos.color = cols[i * 2];
                Gizmos.DrawLine(segs[i * 2], segs[i * 2 + 1]);
            }
            Gizmos.color = prev;
        }
    }
}
