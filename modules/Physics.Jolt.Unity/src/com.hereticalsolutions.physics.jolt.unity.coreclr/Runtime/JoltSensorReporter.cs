using System;
using System.Collections.Generic;
using JoltPhysicsSharp;
using UnityEngine;
using SNVector3 = System.Numerics.Vector3;
using SNMatrix4x4 = System.Numerics.Matrix4x4;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    public sealed class JoltSensorReporter : MonoBehaviour, IJoltContactListener
    {
        public bool logEnterExit = true;

        [SerializeField] JoltRigidBodyComponent monitoredBody;

        public int InsideCount { get; private set; }
        public bool IsTriggered => InsideCount > 0;

        JoltPhysicsScene scene;
        readonly Dictionary<ulong, ContactSnap> prevContacts = new Dictionary<ulong, ContactSnap>();
        readonly Dictionary<ulong, ContactSnap> curContacts = new Dictionary<ulong, ContactSnap>();
        readonly List<CollideShapeResult> collideScratch = new List<CollideShapeResult>();

        struct ContactSnap
        {
            public BodyID SelfID;
            public BodyID OtherID;
            public SNVector3 Normal;
            public float Depth;
            public SNVector3 Point;
            public bool IsSensor;
        }

        void Start()
        {
            if (monitoredBody == null) monitoredBody = GetComponent<JoltRigidBodyComponent>();
        }

        void FixedUpdate()
        {
            PollContacts();
        }

        void PollContacts()
        {
            curContacts.Clear();

            var system = ResolveSystem();
            var body = monitoredBody != null && monitoredBody.RigidBody is JoltRigidBody rb && rb.NativeBody != null ? rb : null;
            if (system == null || body == null)
            {
                DispatchTransitions(added: false);
                prevContacts.Clear();
                return;
            }

            var selfID = body.NativeBodyID;
            var locks = system.BodyLockInterface;

            bool selfIsSensor;
            SNMatrix4x4 com;
            Shape shape;
            var lk = new BodyLockRead();
            locks.LockRead(selfID, out lk);
            if (!lk.Succeeded)
            {
                locks.UnlockRead(lk);
                DispatchTransitions(added: false);
                prevContacts.Clear();
                return;
            }
            shape = lk.Body.Shape;
            com = lk.Body.GetCenterOfMassTransform();
            selfIsSensor = lk.Body.IsSensor;
            locks.UnlockRead(lk);

            var narrowPhase = system.NarrowPhaseQuery;
            collideScratch.Clear();
            narrowPhase.CollideShape(shape, SNVector3.One, com, SNVector3.Zero, CollisionCollectorType.AllHit, collideScratch);

            for (int c = 0; c < collideScratch.Count; c++)
            {
                var r = collideScratch[c];
                if (!r.BodyID2.IsValid || r.BodyID2.ID == selfID.ID) continue;

                uint lo = System.Math.Min(selfID.ID, r.BodyID2.ID);
                uint hi = System.Math.Max(selfID.ID, r.BodyID2.ID);
                ulong key = ((ulong)lo << 32) | hi;
                if (curContacts.ContainsKey(key)) continue;

                bool otherIsSensor = false;
                var lk2 = new BodyLockRead();
                locks.LockRead(r.BodyID2, out lk2);
                if (lk2.Succeeded)
                {
                    otherIsSensor = lk2.Body.IsSensor;
                    locks.UnlockRead(lk2);
                }

                curContacts[key] = new ContactSnap
                {
                    SelfID = selfID,
                    OtherID = r.BodyID2,
                    Normal = r.PenetrationAxis,
                    Depth = r.PenetrationDepth,
                    Point = r.ContactPointOn2,
                    IsSensor = selfIsSensor || otherIsSensor,
                };
            }

            DispatchTransitions(added: true);
            DispatchTransitions(added: false);

            prevContacts.Clear();
            foreach (var kv in curContacts) prevContacts[kv.Key] = kv.Value;
        }

        void DispatchTransitions(bool added)
        {
            var source = added ? curContacts : prevContacts;
            var other = added ? prevContacts : curContacts;
            foreach (var kv in source)
            {
                if (other.ContainsKey(kv.Key)) continue;

                var contact = new JoltContact
                {
                    Self = kv.Value.SelfID,
                    Other = kv.Value.OtherID,
                    WorldNormal = JoltConversionHelpers.ToUnity(kv.Value.Normal),
                    PenetrationDepth = kv.Value.Depth,
                    ContactPoints = new[] { JoltConversionHelpers.ToUnity(kv.Value.Point) },
                    IsSensor = kv.Value.IsSensor,
                    CombinedFriction = 0f,
                    CombinedRestitution = 0f,
                };

                var listeners = GetComponents<IJoltContactListener>();
                for (int i = 0; i < listeners.Length; i++)
                {
                    if (added) listeners[i].OnJoltContactAdded(in contact);
                    else listeners[i].OnJoltContactRemoved(in contact);
                }
            }
        }

        PhysicsSystem ResolveSystem()
        {
            if (scene == null) scene = FindObjectOfType<JoltPhysicsScene>();
            if (scene == null || !scene.IsRunning) return null;
            return scene.Engine?.NativeSystem;
        }

        public void OnJoltContactAdded(in JoltContact contact)
        {
            if (!contact.IsSensor) return;
            InsideCount++;
            if (logEnterExit)
                Debug.Log("[Jolt] '" + name + "' entered by body " + contact.Other.ID +
                          " (depth " + contact.PenetrationDepth.ToString("F4") + ", points " + contact.ContactPoints.Length + ")", gameObject);
        }

        public void OnJoltContactRemoved(in JoltContact contact)
        {
            if (!contact.IsSensor) return;
            InsideCount = Mathf.Max(0, InsideCount - 1);
            if (logEnterExit)
                Debug.Log("[Jolt] '" + name + "' exited by body " + contact.Other.ID, gameObject);
        }
    }
}