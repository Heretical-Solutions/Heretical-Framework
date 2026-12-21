using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Factories;
using HereticalSolutions.Physics.Jolt;
using UnityEngine;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    [DefaultExecutionOrder(-100)]
    public class JoltPhysicsScene : MonoBehaviour
    {
        [Header("Simulation Settings")]
        [SerializeField] private bool initializeOnAwake = true;
        [SerializeField] private bool autoStep = true;
        [SerializeField] private int maxBodies = 10240;
        [SerializeField] private int maxBodyPairs = 65536;
        [SerializeField] private int maxContactConstraints = 10240;
        [SerializeField] private Vector3 gravity = new Vector3(0, -9.81f, 0);

        [Header("Layer Configuration")]
        [SerializeField] private JoltLayerConfigurationScriptableObject layerConfig;

        [Header("Logging")]
        [SerializeField] private bool debugLogging = false;

        private JoltPhysicsEngine engine;
        private ILogger logger;

        public JoltPhysicsEngine Engine => engine;
        public bool IsInitialized => engine != null && engine.IsInitialized;
        public bool IsRunning => engine != null && engine.IsRunning;

        private void Awake()
        {
            logger = LoggerFactoryUnity.BuildDefaultUnityLogger(GetType());

            if (initializeOnAwake)
            {
                Initialize();
            }
        }

        private void FixedUpdate()
        {
            if (engine != null && engine.IsRunning && engine.AutoStep)
            {
                engine.Update(Time.fixedDeltaTime, 1);
            }
        }

        private void OnDestroy()
        {
            engine?.Shutdown();
            engine = null;
        }

        public void Initialize()
        {
            if (engine != null)
            {
                logger.LogWarning("[JoltPhysicsScene] Already initialized.");
                return;
            }

            engine = new JoltPhysicsEngine();
            engine.AutoStep = autoStep;

            if (layerConfig != null)
            {
                engine.SetLayerConfiguration(layerConfig.ToConfiguration());
            }
            else
            {
                var defaultConfig = new JoltLayerConfiguration();
                defaultConfig.Layers.Add(new JoltLayerEntry
                {
                    Name = "Default",
                    ObjectLayerIndex = 0,
                    BroadPhaseLayerIndex = 0
                });
                var collisionMask = new System.Collections.Generic.Dictionary<uint, uint>();
                collisionMask[0] = 1;
                defaultConfig.CollisionMatrix = collisionMask;
                engine.SetLayerConfiguration(defaultConfig);
            }

            engine.Initialize(logger);
            engine.StartSimulation(maxBodies, maxBodyPairs, maxContactConstraints);
            engine.SetGravity(JoltConversionHelpers.ToNumerics(gravity));

            logger.Log("[JoltPhysicsScene] Initialized and running.");
        }

        public void ManualStep(float deltaTime, int collisionSteps = 1)
        {
            engine?.ManualStep(deltaTime, collisionSteps);
        }
    }
}
