using HereticalSolutions.Logging;

namespace HereticalSolutions.Physics.Jolt
{
    public interface IJoltPhysicsEngine
    {
        bool IsInitialized { get; }
        bool IsRunning { get; }

        void Initialize(ILogger logger = null);
        void Shutdown();
        void Update(float deltaTime, int collisionSteps = 1);
        void SetGravity(System.Numerics.Vector3 gravity);
        System.Numerics.Vector3 GetGravity();
    }
}
