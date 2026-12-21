using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Factories;
using HereticalSolutions.Physics.Jolt;
using UnityEngine;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    public class JoltRigidBodyComponent : MonoBehaviour
    {
        [Header("Body Settings")]
        [SerializeField] private JoltMotionType motionType = JoltMotionType.Dynamic;
        [SerializeField] private uint objectLayer = 0;
        [SerializeField] private float mass = 1.0f;
        [SerializeField] private float friction = 0.3f;
        [SerializeField] private float restitution = 0.0f;
        [SerializeField] private float linearDamping = 0.05f;
        [SerializeField] private float angularDamping = 0.05f;
        [SerializeField] private float gravityFactor = 1.0f;
        [SerializeField] private bool isSensor = false;
        [SerializeField] private bool freezePositionX = false;
        [SerializeField] private bool freezePositionY = false;
        [SerializeField] private bool freezePositionZ = false;
        [SerializeField] private bool freezeRotationX = false;
        [SerializeField] private bool freezeRotationY = false;
        [SerializeField] private bool freezeRotationZ = false;

        [Header("References")]
        [SerializeField] private JoltPhysicsScene physicsScene;
        [SerializeField] private JoltColliderComponent colliderComponent;

        private IJoltRigidBody rigidBody;

        public IJoltRigidBody RigidBody => rigidBody;
        public bool IsCreated => rigidBody != null;

        private void Start()
        {
            if (physicsScene == null)
                physicsScene = FindObjectOfType<JoltPhysicsScene>();

            if (colliderComponent == null)
                colliderComponent = GetComponent<JoltColliderComponent>();

            CreateBody();
        }

        private void FixedUpdate()
        {
            if (rigidBody == null || !rigidBody.IsInWorld)
                return;

            if (motionType == JoltMotionType.Dynamic)
            {
                transform.position = JoltConversionHelpers.ToUnity(rigidBody.GetPosition());
                transform.rotation = JoltConversionHelpers.ToUnity(rigidBody.GetRotation());
            }
            else if (motionType == JoltMotionType.Kinematic)
            {
                rigidBody.SetPositionAndRotation(
                    JoltConversionHelpers.ToNumerics(transform.position),
                    JoltConversionHelpers.ToNumerics(transform.rotation));
            }
        }

        private void OnDestroy()
        {
            rigidBody?.Destroy();
        }

        public void CreateBody()
        {
            if (physicsScene == null || !physicsScene.IsRunning)
                return;

            if (colliderComponent == null || colliderComponent.Shape == null)
                return;

            rigidBody = new JoltRigidBody();
            rigidBody.Create(
                physicsScene.Engine,
                colliderComponent.Shape,
                JoltConversionHelpers.ToNumerics(transform.position),
                JoltConversionHelpers.ToNumerics(transform.rotation),
                motionType,
                objectLayer,
                friction,
                restitution,
                linearDamping,
                angularDamping,
                gravityFactor,
                isSensor);

            rigidBody.AddToWorld(JoltActivationMode.Activate);
        }

        public void AddForce(Vector3 force)
        {
            rigidBody?.AddForce(JoltConversionHelpers.ToNumerics(force));
        }

        public void AddImpulse(Vector3 impulse)
        {
            rigidBody?.AddImpulse(JoltConversionHelpers.ToNumerics(impulse));
        }

        public void AddTorque(Vector3 torque)
        {
            rigidBody?.AddTorque(JoltConversionHelpers.ToNumerics(torque));
        }

        public void SetVelocity(Vector3 velocity)
        {
            rigidBody?.SetLinearVelocity(JoltConversionHelpers.ToNumerics(velocity));
        }
    }
}
