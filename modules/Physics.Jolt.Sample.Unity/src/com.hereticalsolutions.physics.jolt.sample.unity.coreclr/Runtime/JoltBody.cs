using System;
using JoltPhysicsSharp;
using UnityEngine;
using JVector3 = System.Numerics.Vector3;
using JQuaternion = System.Numerics.Quaternion;

namespace Heretical.Jolt
{
    [Flags]
    public enum JoltFreeAxis
    {
        None = 0,
        PositionX = 1,
        PositionY = 2,
        PositionZ = 4,
        RotationX = 8,
        RotationY = 16,
        RotationZ = 32,
    }

    [DefaultExecutionOrder(-100)]
    public sealed class JoltBody : MonoBehaviour
    {
        public JoltShapeDef shape = new JoltShapeDef();

        public MotionType motionType = MotionType.Dynamic;
        public JoltObjectLayer layer = JoltObjectLayer.Dynamic;

        [Tooltip("0 = derive from density x shape volume.")]
        public float mass;
        public float density = 1000f;

        public float friction = 0.5f;
        public float restitution = 0.2f;
        public float linearDamping = 0.05f;
        public float angularDamping = 0.05f;
        public float gravityFactor = 1f;

        public bool isSensor;
        public bool allowSleeping = true;
        public bool useContinuousCollision;
        public bool collideKinematicVsNonDynamic;
        public bool applyGyroscopicForce;

        public Vector3 initialLinearVelocity;
        public Vector3 initialAngularVelocity;

        public JoltFreeAxis freeAxes = JoltFreeAxis.None;

        public Body JoltBodyHandle { get; private set; }
        public Shape JoltShape { get; private set; }
        public bool HasJoltBody => JoltBodyHandle != null && JoltBodyHandle.Handle != 0;

        JoltWorld world;
        Vector3 pushedPosition;
        Quaternion pushedRotation;
        bool pushedValid;

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            Create();
        }

        void OnDisable() => DestroyJoltBody();

        public void Create()
        {
            if (HasJoltBody) return;
            world = JoltWorld.Ensure();
            if (world == null || !JoltWorld.IsInitialized) return;

            var settings = shape.Build(gameObject);
            if (settings == null) return;

            JoltShape = settings.Create();
            settings.Dispose();
            if (JoltShape == null || JoltShape.Handle == 0)
            {
                Debug.LogError("[Jolt] Shape creation failed for '" + name + "'.", this);
                return;
            }

            var mp = JoltShape.MassProperties;
            var targetMass = mass > 0f ? mass : JoltShape.Volume * density;
            if (targetMass > 0f && Mathf.Abs(targetMass - mp.Mass) > 1e-3f)
                mp.ScaleToMass(targetMass);

            var creation = new BodyCreationSettings(JoltShape, transform.position.ToJolt(), transform.rotation.ToJolt(), motionType, layer.ToJolt())
            {
                Friction = friction,
                Restitution = restitution,
                LinearDamping = linearDamping,
                AngularDamping = angularDamping,
                GravityFactor = gravityFactor,
                IsSensor = isSensor,
                AllowSleeping = allowSleeping,
                CollideKinematicVsNonDynamic = collideKinematicVsNonDynamic,
                ApplyGyroscopicForce = applyGyroscopicForce,
                MotionQuality = useContinuousCollision ? MotionQuality.LinearCast : MotionQuality.Discrete,
                LinearVelocity = initialLinearVelocity.ToJolt(),
                AngularVelocity = initialAngularVelocity.ToJolt(),
                AllowedDOFs = BuildDofs(freeAxes),
                OverrideMassProperties = OverrideMassProperties.MassAndInertiaProvided,
                MassPropertiesOverride = mp,
            };

            JoltBodyHandle = world.Bodies.CreateBody(creation);
            creation.Dispose();

            if (JoltBodyHandle == null || JoltBodyHandle.Handle == 0)
            {
                Debug.LogError("[Jolt] CreateBody failed for '" + name + "'.", this);
                var s = JoltShape; JoltShape = null; s?.Dispose();
                return;
            }

            world.Bodies.AddBody(JoltBodyHandle, Activation.Activate);
            world.Register(this);
            pushedPosition = transform.position;
            pushedRotation = transform.rotation;
            pushedValid = true;
        }

        public void DestroyJoltBody()
        {
            var w = world;
            if (w != null) w.Unregister(this);
            if (JoltBodyHandle != null && w != null && JoltWorld.IsInitialized)
                w.Bodies.RemoveAndDestroyBody(JoltBodyHandle.ID);
            JoltBodyHandle = null;
            var s = JoltShape;
            JoltShape = null;
            s?.Dispose();
            pushedValid = false;
        }

        public static AllowedDOFs BuildDofs(JoltFreeAxis f)
        {
            var dofs = AllowedDOFs.All;
            if ((f & JoltFreeAxis.PositionX) != 0) dofs &= ~AllowedDOFs.TranslationX;
            if ((f & JoltFreeAxis.PositionY) != 0) dofs &= ~AllowedDOFs.TranslationY;
            if ((f & JoltFreeAxis.PositionZ) != 0) dofs &= ~AllowedDOFs.TranslationZ;
            if ((f & JoltFreeAxis.RotationX) != 0) dofs &= ~AllowedDOFs.RotationX;
            if ((f & JoltFreeAxis.RotationY) != 0) dofs &= ~AllowedDOFs.RotationY;
            if ((f & JoltFreeAxis.RotationZ) != 0) dofs &= ~AllowedDOFs.RotationZ;
            return dofs;
        }

        public void SyncFromJolt()
        {
            if (!HasJoltBody) return;

            if (motionType == MotionType.Dynamic || motionType == MotionType.Kinematic)
            {
                var p = JoltBodyHandle.Position.ToUnity();
                var r = JoltBodyHandle.Rotation.ToUnity();
                if ((p - transform.position).sqrMagnitude > 1e-12f) transform.position = p;
                if (Quaternion.Dot(r, transform.rotation) < 0.999999f) transform.rotation = r;
                pushedPosition = transform.position;
                pushedRotation = transform.rotation;
                return;
            }

            if (!pushedValid)
            {
                PushTransform();
                return;
            }

            if ((transform.position - pushedPosition).sqrMagnitude > 1e-8f ||
                Quaternion.Dot(transform.rotation, pushedRotation) < 0.999999f)
            {
                PushTransform();
                world.Bodies.ActivateBody(JoltBodyHandle.ID);
            }
        }

        void PushTransform()
        {
            if (!HasJoltBody) return;
            world.Bodies.SetPositionAndRotation(JoltBodyHandle.ID, transform.position.ToJolt(), transform.rotation.ToJolt(), Activation.DontActivate);
            pushedPosition = transform.position;
            pushedRotation = transform.rotation;
            pushedValid = true;
        }

        public Vector3 LinearVelocity
        {
            get => HasJoltBody ? JoltBodyHandle.GetLinearVelocity().ToUnity() : Vector3.zero;
            set
            {
                if (!HasJoltBody) return;
                world.Bodies.SetLinearVelocity(JoltBodyHandle.ID, value.ToJolt());
                world.Bodies.ActivateBody(JoltBodyHandle.ID);
            }
        }

        public Vector3 AngularVelocity
        {
            get => HasJoltBody ? JoltBodyHandle.GetAngularVelocity().ToUnity() : Vector3.zero;
            set
            {
                if (!HasJoltBody) return;
                world.Bodies.SetAngularVelocity(JoltBodyHandle.ID, value.ToJolt());
                world.Bodies.ActivateBody(JoltBodyHandle.ID);
            }
        }

        public float Mass
        {
            get
            {
                if (!HasJoltBody) return 0f;
                var mp = JoltBodyHandle.MotionProperties;
                if (mp.IsNull) return 0f;
                var inv = mp.InverseMassUnchecked;
                return inv <= 0f ? 0f : 1f / inv;
            }
        }

        public float InverseMass => HasJoltBody && !JoltBodyHandle.MotionProperties.IsNull ? JoltBodyHandle.MotionProperties.InverseMassUnchecked : 0f;

        public Vector3 WorldBoundsCenter => HasJoltBody ? JoltBodyHandle.WorldSpaceBounds.Center.ToUnity() : transform.position;
        public Vector3 WorldBoundsSize => HasJoltBody ? JoltBodyHandle.WorldSpaceBounds.Size.ToUnity() : Vector3.zero;

        public void AddForce(Vector3 force)
        {
            if (!HasJoltBody) return;
            world.Bodies.AddForce(JoltBodyHandle.ID, force.ToJolt());
            world.Bodies.ActivateBody(JoltBodyHandle.ID);
        }

        public void AddForceAtPosition(Vector3 force, Vector3 worldPosition)
        {
            if (!HasJoltBody) return;
            world.Bodies.AddForce(JoltBodyHandle.ID, force.ToJolt(), worldPosition.ToJolt());
            world.Bodies.ActivateBody(JoltBodyHandle.ID);
        }

        public void AddTorque(Vector3 torque)
        {
            if (!HasJoltBody) return;
            world.Bodies.AddTorque(JoltBodyHandle.ID, torque.ToJolt());
            world.Bodies.ActivateBody(JoltBodyHandle.ID);
        }

        public void AddImpulse(Vector3 impulse)
        {
            if (!HasJoltBody) return;
            world.Bodies.AddImpulse(JoltBodyHandle.ID, impulse.ToJolt());
            world.Bodies.ActivateBody(JoltBodyHandle.ID);
        }

        public void AddImpulseAtPosition(Vector3 impulse, Vector3 worldPosition)
        {
            if (!HasJoltBody) return;
            world.Bodies.AddImpulse(JoltBodyHandle.ID, impulse.ToJolt(), worldPosition.ToJolt());
            world.Bodies.ActivateBody(JoltBodyHandle.ID);
        }

        public void AddAngularImpulse(Vector3 impulse)
        {
            if (!HasJoltBody) return;
            world.Bodies.AddAngularImpulse(JoltBodyHandle.ID, impulse.ToJolt());
            world.Bodies.ActivateBody(JoltBodyHandle.ID);
        }

        public void MoveKinematic(Vector3 position, Quaternion rotation, float deltaTime)
        {
            if (!HasJoltBody) return;
            JoltBodyHandle.MoveKinematic(position.ToJolt(), rotation.ToJolt(), deltaTime);
        }

        public void Wake() { if (HasJoltBody) world.Bodies.ActivateBody(JoltBodyHandle.ID); }
        public void Sleep() { if (HasJoltBody) world.Bodies.DeactivateBody(JoltBodyHandle.ID); }
        public bool IsAsleep => HasJoltBody && !world.Bodies.IsActive(JoltBodyHandle.ID);

        public void SetFriction(float f) { if (HasJoltBody) world.Bodies.SetFriction(JoltBodyHandle.ID, f); }
        public void SetRestitution(float r) { if (HasJoltBody) world.Bodies.SetRestitution(JoltBodyHandle.ID, r); }
        public void SetGravityFactor(float g) { if (HasJoltBody) world.Bodies.SetGravityFactor(JoltBodyHandle.ID, g); }
        public void SetSensor(bool v) { if (HasJoltBody) world.Bodies.SetIsSensor(JoltBodyHandle.ID, v); }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            if (!HasJoltBody) return;
            world.Bodies.SetPositionAndRotation(JoltBodyHandle.ID, position.ToJolt(), rotation.ToJolt(), Activation.Activate);
            transform.SetPositionAndRotation(position, rotation);
            pushedPosition = position;
            pushedRotation = rotation;
        }

        void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying || !HasJoltBody) return;
            Gizmos.color = motionType == MotionType.Static ? Color.cyan : motionType == MotionType.Kinematic ? Color.yellow : Color.white;
            var b = JoltBodyHandle.WorldSpaceBounds;
            Gizmos.DrawWireCube(b.Center.ToUnity(), b.Size.ToUnity());
        }
    }
}
