using System.Collections.Generic;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Physics.Jolt
{
    public interface IJoltRigidBody
    {
        uint BodyID { get; }
        bool IsInWorld { get; }

        void Create(
            IJoltPhysicsEngine engine,
            IJoltCollisionShape shape,
            System.Numerics.Vector3 position,
            System.Numerics.Quaternion rotation,
            JoltMotionType motionType,
            uint objectLayer,
            float friction = 0.3f,
            float restitution = 0.0f,
            float linearDamping = 0.05f,
            float angularDamping = 0.05f,
            float gravityFactor = 1.0f,
            bool isSensor = false);

        void AddToWorld(JoltActivationMode activation = JoltActivationMode.Activate);
        void RemoveFromWorld();
        void Destroy();

        System.Numerics.Vector3 GetPosition();
        System.Numerics.Quaternion GetRotation();
        void SetPosition(System.Numerics.Vector3 position);
        void SetRotation(System.Numerics.Quaternion rotation);
        void SetPositionAndRotation(System.Numerics.Vector3 position, System.Numerics.Quaternion rotation);

        System.Numerics.Vector3 GetLinearVelocity();
        void SetLinearVelocity(System.Numerics.Vector3 velocity);
        System.Numerics.Vector3 GetAngularVelocity();
        void SetAngularVelocity(System.Numerics.Vector3 velocity);

        void AddForce(System.Numerics.Vector3 force);
        void AddImpulse(System.Numerics.Vector3 impulse);
        void AddTorque(System.Numerics.Vector3 torque);

        JoltMotionType MotionType { get; set; }
        void SetObjectLayer(uint layer);

        bool IsActive { get; }
        void Activate();
        void Deactivate();
    }
}
