using System.Numerics;
using HereticalSolutions.Logging;
using JoltPhysicsSharp;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Physics.Jolt
{
    public class JoltRigidBody : IJoltRigidBody
    {
        private ILogger logger;
        private IJoltPhysicsEngine engine;
        private JoltPhysicsEngine joltEngine;
        private Body body;
        private BodyID bodyID;
        private Shape nativeShape;
        private IJoltCollisionShape shapeWrapper;

        public uint BodyID => bodyID.ID;
        public bool IsInWorld { get; private set; }

        public Body NativeBody => body;
        public BodyID NativeBodyID => bodyID;

        public void Create(
            IJoltPhysicsEngine engine,
            IJoltCollisionShape shape,
            Vector3 position,
            System.Numerics.Quaternion rotation,
            JoltMotionType motionType,
            uint objectLayer,
            float friction = 0.3f,
            float restitution = 0.0f,
            float linearDamping = 0.05f,
            float angularDamping = 0.05f,
            float gravityFactor = 1.0f,
            bool isSensor = false)
        {
            this.engine = engine;
            this.shapeWrapper = shape;
            joltEngine = engine as JoltPhysicsEngine;
            nativeShape = shape.GetUnderlyingShape() as Shape;

            var joltMotionType = (MotionType)(int)motionType;
            var joltObjectLayer = new ObjectLayer(objectLayer);

            using var creationSettings = new BodyCreationSettings(
                nativeShape,
                position,
                rotation,
                joltMotionType,
                joltObjectLayer);

            creationSettings.Friction = friction;
            creationSettings.Restitution = restitution;
            creationSettings.LinearDamping = linearDamping;
            creationSettings.AngularDamping = angularDamping;
            creationSettings.GravityFactor = gravityFactor;
            creationSettings.IsSensor = isSensor;
            creationSettings.AllowSleeping = true;

            body = joltEngine.BodyInterface.CreateBody(creationSettings);
            bodyID = body.ID;
        }

        public void AddToWorld(JoltActivationMode activation = JoltActivationMode.Activate)
        {
            if (IsInWorld)
                return;

            var joltActivation = (Activation)(int)activation;
            joltEngine.BodyInterface.AddBody(bodyID, joltActivation);
            IsInWorld = true;
        }

        public void RemoveFromWorld()
        {
            if (!IsInWorld)
                return;

            joltEngine.BodyInterface.RemoveBody(bodyID);
            IsInWorld = false;
        }

        public void Destroy()
        {
            if (IsInWorld)
            {
                joltEngine.BodyInterface.RemoveAndDestroyBody(bodyID);
                IsInWorld = false;
            }
            else if (body != null)
            {
                joltEngine.BodyInterface.DestroyBody(bodyID);
            }

            body = null;
        }

        public Vector3 GetPosition()
        {
            return joltEngine.BodyInterface.GetPosition(bodyID);
        }

        public System.Numerics.Quaternion GetRotation()
        {
            return joltEngine.BodyInterface.GetRotation(bodyID);
        }

        public void SetPosition(Vector3 position)
        {
            joltEngine.BodyInterface.SetPosition(bodyID, position, Activation.DontActivate);
        }

        public void SetRotation(System.Numerics.Quaternion rotation)
        {
            joltEngine.BodyInterface.SetRotation(bodyID, rotation, Activation.DontActivate);
        }

        public void SetPositionAndRotation(Vector3 position, System.Numerics.Quaternion rotation)
        {
            joltEngine.BodyInterface.SetPositionAndRotation(bodyID, position, rotation, Activation.DontActivate);
        }

        public Vector3 GetLinearVelocity()
        {
            return joltEngine.BodyInterface.GetLinearVelocity(bodyID);
        }

        public void SetLinearVelocity(Vector3 velocity)
        {
            joltEngine.BodyInterface.SetLinearVelocity(bodyID, velocity);
        }

        public Vector3 GetAngularVelocity()
        {
            return joltEngine.BodyInterface.GetAngularVelocity(bodyID);
        }

        public void SetAngularVelocity(Vector3 velocity)
        {
            joltEngine.BodyInterface.SetAngularVelocity(bodyID, velocity);
        }

        public void AddForce(Vector3 force)
        {
            joltEngine.BodyInterface.AddForce(bodyID, force);
        }

        public void AddImpulse(Vector3 impulse)
        {
            joltEngine.BodyInterface.AddImpulse(bodyID, impulse);
        }

        public void AddTorque(Vector3 torque)
        {
            joltEngine.BodyInterface.AddTorque(bodyID, torque);
        }

        public JoltMotionType MotionType
        {
            get => (JoltMotionType)(int)joltEngine.BodyInterface.GetMotionType(bodyID);
            set => joltEngine.BodyInterface.SetMotionType(bodyID, (MotionType)(int)value, Activation.Activate);
        }

        public void SetObjectLayer(uint layer)
        {
            joltEngine.BodyInterface.SetObjectLayer(bodyID, new ObjectLayer(layer));
        }

        public bool IsActive => joltEngine.BodyInterface.IsActive(bodyID);

        public void Activate()
        {
            joltEngine.BodyInterface.ActivateBody(bodyID);
        }

        public void Deactivate()
        {
            joltEngine.BodyInterface.DeactivateBody(bodyID);
        }
    }
}
