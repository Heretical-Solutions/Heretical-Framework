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

            jobSystem = new JobSystemThreadPool();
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

            accumulatedTime = 0f;
            IsRunning = true;

            logger?.Log($"[JoltPhysicsEngine] Simulation started. MaxBodies={maxBodies}");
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
