using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Logging;
using JoltPhysicsSharp;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Physics.Jolt
{
    public class JoltPhysicsEngine : IJoltPhysicsEngine
    {
        private ILogger logger;
        private PhysicsSystem physicsSystem;
        private JobSystem jobSystem;
        private TempAllocator tempAllocator;
        private BodyInterface bodyInterface;
        private BodyInterface bodyInterfaceNoLock;

        private ObjectLayerPairFilterTable objectLayerPairFilter;
        private BroadPhaseLayerInterfaceTable broadPhaseLayerInterface;
        private ObjectVsBroadPhaseLayerFilterTable objectVsBroadPhaseLayerFilter;

        private JoltLayerConfiguration layerConfiguration;
        private bool autoStep = true;
        private float accumulatedTime;

        // The sensor contact-event transport (feature addition to the merged
        // Physics.Jolt module, a behavior change to already-merged code). The
        // managed contact-event bridge produces JoltContactEvent values on Jolt
        // job worker threads into the MPMC ring buffer; this engine drains the
        // buffer on the main thread after each step and raises the managed
        // sensor enter/exit events there. The job system runs numThreads
        // job-system threads (the owner's constraint: at least 4) so the
        // worker-thread event handlers are exercised across threads.
        private JoltContactEventBridge contactEventBridge;
        private int jobSystemThreads = 4;

        // The set of sensor contact pairs currently active, keyed by an
        // order-insensitive body-id pair. The managed contact-event bridge emits
        // removal events without the sensor flag (Jolt does not expose it on the
        // removal callback), so the drain cannot filter removals by IsSensor; it
        // matches removals against this set (the pairs whose enter event was
        // observed) to raise the exit events. The drain runs only on the main
        // thread, so the set needs no lock.
        private readonly HashSet<ulong> activeSensorContacts = new HashSet<ulong>();

        /// <summary>
        /// Raised on the main thread after each step for every sensor contact
        /// that began this step (the worker-thread contact-event handler produced
        /// it into the ring buffer; the drain delivers it here). The arguments
        /// are the two bodies' Jolt body ids.
        /// </summary>
        public event Action<uint, uint> SensorContactEntered;

        /// <summary>
        /// Raised on the main thread after each step for every sensor contact
        /// that ended this step. The arguments are the body ids from the native
        /// sub-shape pair.
        /// </summary>
        public event Action<uint, uint> SensorContactExited;

        /// <summary>
        /// The number of job-system threads the engine runs (the owner's
        /// constraint: at least 4). Set before <c>StartSimulation</c>; the
        /// worker-thread contact callbacks are exercised across these threads.
        /// </summary>
        public int JobSystemThreads
        {
            get => jobSystemThreads;
            set => jobSystemThreads = value < 1 ? 1 : value;
        }

        public bool IsInitialized { get; private set; }
        public bool IsRunning { get; private set; }
        public bool AutoStep
        {
            get => autoStep;
            set => autoStep = value;
        }

        public PhysicsSystem NativeSystem => physicsSystem;
        public BodyInterface BodyInterface => bodyInterface;
        public BodyInterface BodyInterfaceNoLock => bodyInterfaceNoLock;
        public BodyLockInterface? BodyLockInterface => physicsSystem?.BodyLockInterface;
        public TempAllocator TempAllocator => tempAllocator;
        public JoltLayerConfiguration LayerConfiguration => layerConfiguration;

        public void Initialize(ILogger logger = null)
        {
            if (IsInitialized)
            {
                logger?.LogWarning("[JoltPhysicsEngine] Already initialized.");
                return;
            }

            this.logger = logger;

            if (!Foundation.Init(doublePrecision: false))
            {
                this.logger?.LogError("[JoltPhysicsEngine] Failed to initialize Jolt Foundation.");
                return;
            }

            this.logger?.Log("[JoltPhysicsEngine] Jolt Foundation initialized.");
            IsInitialized = true;
        }

        public void SetLayerConfiguration(JoltLayerConfiguration config)
        {
            layerConfiguration = config;

            var layerCount = (uint)config.LayerCount;
            var broadPhaseCount = (uint)config.LayerCount;

            objectLayerPairFilter = new ObjectLayerPairFilterTable(layerCount);
            broadPhaseLayerInterface = new BroadPhaseLayerInterfaceTable(layerCount, broadPhaseCount);

            for (uint i = 0; i < layerCount; i++)
            {
                broadPhaseLayerInterface.MapObjectToBroadPhaseLayer(
                    new ObjectLayer(i),
                    new BroadPhaseLayer((byte)i));

                for (uint j = 0; j < layerCount; j++)
                {
                    if (config.CanLayersCollide(i, j))
                        objectLayerPairFilter.EnableCollision(new ObjectLayer(i), new ObjectLayer(j));
                    else
                        objectLayerPairFilter.DisableCollision(new ObjectLayer(i), new ObjectLayer(j));
                }
            }

            objectVsBroadPhaseLayerFilter = new ObjectVsBroadPhaseLayerFilterTable(
                broadPhaseLayerInterface, broadPhaseCount,
                objectLayerPairFilter, layerCount);
        }

        public void StartSimulation(int maxBodies = 10240, int maxBodyPairs = 65536, int maxContactConstraints = 10240)
        {
            if (!IsInitialized)
            {
                logger?.LogError("[JoltPhysicsEngine] Must call Initialize() before StartSimulation().");
                return;
            }

            if (IsRunning)
            {
                logger?.LogWarning("[JoltPhysicsEngine] Simulation already running.");
                return;
            }

            if (layerConfiguration == null)
            {
                logger?.LogError("[JoltPhysicsEngine] Must call SetLayerConfiguration() before StartSimulation().");
                return;
            }

            jobSystem = new JobSystemThreadPool(new JobSystemThreadPoolConfig
            {
                // The owner's constraint: at least 4 job-system threads so the
                // worker-thread contact callbacks are exercised across threads.
                numThreads = jobSystemThreads,
            });
            tempAllocator = TempAllocator.CreateDefault();

            var settings = new PhysicsSystemSettings
            {
                MaxBodies = maxBodies,
                MaxBodyPairs = maxBodyPairs,
                MaxContactConstraints = maxContactConstraints,
                ObjectLayerPairFilter = objectLayerPairFilter,
                BroadPhaseLayerInterface = broadPhaseLayerInterface,
                ObjectVsBroadPhaseLayerFilter = objectVsBroadPhaseLayerFilter,
            };

            physicsSystem = new PhysicsSystem(settings);
            bodyInterface = physicsSystem.BodyInterface;
            bodyInterfaceNoLock = physicsSystem.BodyInterfaceNoLock;

            // Bridge the managed sensor contact events over the MPMC ring
            // buffer (feature addition to the merged Physics.Jolt module, a
            // behavior change to already-merged code). JoltPhysicsSharp raises
            // OnContactAdded/OnContactRemoved from its own [UnmanagedCallersOnly]
            // callbacks on the job-system worker threads; the bridge subscribes
            // to those managed events (keeping JoltPhysicsSharp's single native
            // contact listener intact — no listener replacement) and produces
            // JoltContactEvent values into the buffer. The engine drains the
            // buffer on the main thread after each step. Instance-scoped so
            // multiple engines coexist.
            contactEventBridge = new JoltContactEventBridge(
                physicsSystem);

            // Reset the active sensor-contact tracking set for the fresh run
            // (body ids may be reused across runs; a stale pair would otherwise
            // raise a spurious exit).
            activeSensorContacts.Clear();

            accumulatedTime = 0f;
            IsRunning = true;

            logger?.Log($"[JoltPhysicsEngine] Simulation started. MaxBodies={maxBodies}, JobThreads={jobSystemThreads}");
        }

        /// <summary>
        /// Drains the sensor contact ring buffer on the main thread + raises the
        /// managed sensor enter/exit events. Called after each physics step
        /// (the worker-thread native callbacks produced the events into the
        /// buffer during the step).
        /// </summary>
        private void DrainContactEvents()
        {
            if (contactEventBridge == null)
            {
                return;
            }

            var ringBuffer = contactEventBridge.RingBuffer;

            while (ringBuffer.TryConsume(out var contactEvent))
            {
                if (contactEvent.Kind == JoltContactEventKind.Added)
                {
                    // Only sensor contacts raise the events (the demo's pickup
                    // trigger consumes sensors only). The enter event carries the
                    // sensor flag, so a non-sensor contact is skipped here.
                    if (!contactEvent.IsSensor)
                        continue;

                    // Track the pair as active (idempotent — a duplicate enter
                    // from a re-added contact does not double-add).
                    activeSensorContacts.Add(
                        MakeSensorContactKey(
                            contactEvent.BodyId1,
                            contactEvent.BodyId2));

                    SensorContactEntered?.Invoke(
                        contactEvent.BodyId1,
                        contactEvent.BodyId2);
                }
                else
                {
                    // The removal event carries no sensor flag (Jolt does not
                    // expose it on the removal callback), so a removal is a sensor
                    // exit only when its pair was previously observed as a sensor
                    // enter — i.e. it is in the active set. Non-sensor removals
                    // (the pair was never a sensor enter) are skipped.
                    var key = MakeSensorContactKey(
                        contactEvent.BodyId1,
                        contactEvent.BodyId2);

                    if (activeSensorContacts.Remove(key))
                    {
                        SensorContactExited?.Invoke(
                            contactEvent.BodyId1,
                            contactEvent.BodyId2);
                    }
                }
            }
        }

        /// <summary>
        /// Builds an order-insensitive key for a sensor contact pair (the two body
        /// ids), so the enter/exit match does not depend on Jolt's body ordering
        /// across the two callbacks.
        /// </summary>
        private static ulong MakeSensorContactKey(
            uint bodyId1,
            uint bodyId2)
        {
            var low = Math.Min(bodyId1, bodyId2);
            var high = Math.Max(bodyId1, bodyId2);

            return ((ulong)low << 32) | high;
        }

        public void Update(float deltaTime, int collisionSteps = 1)
        {
            if (!IsRunning)
                return;

            if (autoStep)
            {
                accumulatedTime += deltaTime;
                var fixedDeltaTime = deltaTime;

                while (accumulatedTime >= fixedDeltaTime)
                {
                    var error = physicsSystem.Update(fixedDeltaTime, collisionSteps, tempAllocator, jobSystem);
                    if (error != PhysicsUpdateError.None)
                    {
                        logger?.LogWarning($"[JoltPhysicsEngine] Physics update error: {error}");
                    }
                    accumulatedTime -= fixedDeltaTime;
                }
            }

            // Drain the sensor contact events the worker-thread event handlers
            // produced during the step (the main-thread event surface).
            DrainContactEvents();
        }

        public void ManualStep(float deltaTime, int collisionSteps = 1)
        {
            if (!IsRunning)
                return;

            var error = physicsSystem.Update(deltaTime, collisionSteps, tempAllocator, jobSystem);
            if (error != PhysicsUpdateError.None)
            {
                logger?.LogWarning($"[JoltPhysicsEngine] Manual step error: {error}");
            }

            // Drain the sensor contact events the worker-thread event handlers
            // produced during the step (the main-thread event surface).
            DrainContactEvents();
        }

        public void SetGravity(Vector3 gravity)
        {
            if (physicsSystem != null)
                physicsSystem.Gravity = gravity;
        }

        public Vector3 GetGravity()
        {
            return physicsSystem?.Gravity ?? new Vector3(0, -9.81f, 0);
        }

        public void Shutdown()
        {
            // Dispose the contact-event bridge before the physics system is
            // disposed (it unsubscribes from the system's managed contact
            // events).
            contactEventBridge?.Dispose();
            contactEventBridge = null;

            activeSensorContacts.Clear();

            if (physicsSystem != null)
            {
                physicsSystem.Dispose();
                physicsSystem = null;
            }

            jobSystem?.Dispose();
            jobSystem = null;

            tempAllocator?.Dispose();
            tempAllocator = null;

            objectLayerPairFilter?.Dispose();
            objectLayerPairFilter = null;

            broadPhaseLayerInterface?.Dispose();
            broadPhaseLayerInterface = null;

            objectVsBroadPhaseLayerFilter?.Dispose();
            objectVsBroadPhaseLayerFilter = null;

            if (IsInitialized)
            {
                Foundation.Shutdown();
                logger?.Log("[JoltPhysicsEngine] Jolt Foundation shut down.");
            }

            IsInitialized = false;
            IsRunning = false;
            accumulatedTime = 0f;
        }
    }
}
