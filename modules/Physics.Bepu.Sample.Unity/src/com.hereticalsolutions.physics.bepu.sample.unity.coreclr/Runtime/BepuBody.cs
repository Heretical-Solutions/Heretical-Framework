using System;
using BepuPhysics;
using BepuPhysics.Collidables;
using UnityEngine;
using UVector3 = UnityEngine.Vector3;
using UQuaternion = UnityEngine.Quaternion;

namespace Heretical.Bepu
{
    public enum BepuMotionType
    {
        Dynamic,
        Kinematic,
        Static,
    }

    [DefaultExecutionOrder(-100)]
    public sealed class BepuBody : MonoBehaviour
    {
        public BepuShapeDef shape = new BepuShapeDef();
        public BepuMotionType motionType = BepuMotionType.Dynamic;

        public float mass = 1f;
        [Tooltip("Ignored when mass is nonzero. Bepu derives inertia from mass, not density.")]
        public float density = 100f;

        [Header("Contact response (resolved per pair, not per body)")]
        public float friction = 0.5f;
        [Range(0f, 1f)] public float bounciness = 0.2f;
        public float gravityScale = 1f;

        [Tooltip("Sensors generate no contact constraints; overlaps are still reported through IBepuContactListener.")]
        public bool isSensor;

        public bool startAwake = true;
        public UVector3 initialLinearVelocity;
        public UVector3 initialAngularVelocity;
        [Tooltip("Only affects continuous collision detection on this collidable.")]
        public bool useContinuousCollision;

        public BodyHandle? BodyHandle { get; private set; }
        public StaticHandle? StaticHandle { get; private set; }
        public TypedIndex ShapeIndex { get; private set; }
        public BodyInertia LastInertia { get; private set; }
        public bool HasBepuBody => BodyHandle.HasValue || StaticHandle.HasValue;
        public bool IsStatic => motionType == BepuMotionType.Static;
        public bool IsMover => !IsStatic || isSensor;
        public bool Exists => HasBepuBody && world != null && BepuWorld.IsInitialized;

        BepuWorld world;

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            Create();
        }

        void OnDisable() => DestroyBepuBody();

        public void Create()
        {
            if (HasBepuBody) return;
            world = BepuWorld.Ensure();
            if (world == null || !BepuWorld.IsInitialized) return;

            var effectiveMass = mass > 0f ? mass : Mathf.Max(1e-6f, Volume() * density);
            ShapeIndex = shape.Add(world, gameObject, IsStatic ? 1f : effectiveMass, out var inertia);
            LastInertia = inertia;

            var position = transform.position.ToBepu();
            if (shape.CenterOffset != Vector3.zero)
                position += shape.CenterOffset.ToBepu();
            var pose = new RigidPose(position, transform.rotation.ToBepu());

            var continuity = useContinuousCollision ? ContinuousDetection.Continuous() : ContinuousDetection.Discrete;

            if (IsStatic)
            {
                var handle = world.Statics.Add(new StaticDescription(pose, ShapeIndex, continuity));
                StaticHandle = handle;
                world.Materials[handle] = new BepuMaterial { Friction = friction, Bounciness = bounciness, GravityScale = 0f };
                world.RegisterStatic(this, handle.Value, isSensor);
            }
            else
            {
                var collidable = new CollidableDescription(ShapeIndex, continuity);
                var velocity = new BodyVelocity(initialLinearVelocity.ToBepu(), initialAngularVelocity.ToBepu());
                var activity = new BodyActivityDescription(0.1f);

                BodyDescription description;
                if (motionType == BepuMotionType.Kinematic)
                    description = BodyDescription.CreateKinematic(pose, velocity, collidable, activity);
                else
                    description = BodyDescription.CreateDynamic(pose, velocity, inertia, collidable, activity);

                var handle = world.Bodies.Add(description);
                BodyHandle = handle;
                world.Materials[handle] = new BepuMaterial
                {
                    Friction = friction,
                    Bounciness = bounciness,
                    GravityScale = motionType == BepuMotionType.Kinematic ? 0f : gravityScale,
                };
                var r = world.Bodies[handle];
                if (!startAwake) r.Awake = false;
                world.RegisterBody(this, handle.Value, isSensor);
            }
        }

        public void DestroyBepuBody()
        {
            var w = world ?? BepuWorld.Instance;
            // While the world is being disposed, the Simulation frees this body itself. Touching
            // the collections during that window is what produced the stale-handle assertions.
            if (BepuWorld.ShouldSkipPerObjectTeardown)
            {
                BodyHandle = null;
                StaticHandle = null;
                world = null;
                return;
            }
            if (w != null && BepuWorld.IsInitialized)
            {
                if (StaticHandle.HasValue) w.Statics.Remove(StaticHandle.Value);
                if (BodyHandle.HasValue) w.Bodies.Remove(BodyHandle.Value);
                w.Unregister(this);
            }
            BodyHandle = null;
            StaticHandle = null;
            world = null;
        }

        float Volume()
        {
            switch (shape.kind)
            {
                case BepuShapeKind.Box: return shape.size.x * shape.size.y * shape.size.z;
                case BepuShapeKind.Sphere: return (4f / 3f) * MathF.PI * shape.radius * shape.radius * shape.radius;
                case BepuShapeKind.Capsule:
                case BepuShapeKind.Cylinder: return MathF.PI * shape.radius * shape.radius * shape.length;
                default: return 1f;
            }
        }

        public void SyncFromBepu()
        {
            if (IsStatic || !BodyHandle.HasValue) return;
            var r = world.Bodies[BodyHandle.Value];
            var p = r.Pose.Position.ToUnity();
            var o = r.Pose.Orientation.ToUnity();
            if ((p - transform.position).sqrMagnitude > 1e-12f) transform.position = p;
            if (UQuaternion.Dot(o, transform.rotation) < 0.999999f) transform.rotation = o;
        }

        public UVector3 LinearVelocity
        {
            get { if (!CanRead) return UVector3.zero; return world.Bodies[BodyHandle.Value].Velocity.Linear.ToUnity(); }
            set { if (!CanRead) return; var r = world.Bodies[BodyHandle.Value]; var v = r.Velocity; v.Linear = value.ToBepu(); r.Velocity = v; }
        }

        public UVector3 AngularVelocity
        {
            get { if (!CanRead) return UVector3.zero; return world.Bodies[BodyHandle.Value].Velocity.Angular.ToUnity(); }
            set { if (!CanRead) return; var r = world.Bodies[BodyHandle.Value]; var v = r.Velocity; v.Angular = value.ToBepu(); r.Velocity = v; }
        }

        bool CanRead => BodyHandle.HasValue && world != null && BepuWorld.IsInitialized;

        public float ActualMass => CanRead ? 1f / world.Bodies[BodyHandle.Value].LocalInertia.InverseMass : 0f;

        public void ApplyLinearImpulse(UVector3 impulse)
        {
            if (!CanRead) return;
            var r = world.Bodies[BodyHandle.Value];
            r.ApplyLinearImpulse(impulse.ToBepu());
            r.Awake = true;
        }

        public void ApplyAngularImpulse(UVector3 impulse)
        {
            if (!CanRead) return;
            var r = world.Bodies[BodyHandle.Value];
            r.ApplyAngularImpulse(impulse.ToBepu());
            r.Awake = true;
        }

        public void ApplyImpulseAt(UVector3 impulse, UVector3 worldPoint)
        {
            if (!CanRead) return;
            var r = world.Bodies[BodyHandle.Value];
            r.ApplyImpulse(impulse.ToBepu(), (worldPoint.ToBepu() - r.Pose.Position));
            r.Awake = true;
        }

        // Bepu has no persistent force accumulator; a force is applied as an impulse sized by the
        // timestep at the moment of application, which is the equivalent of one integration step.
        public void AddForce(UVector3 force) => ApplyLinearImpulse(force * Time.fixedDeltaTime);
        public void AddTorque(UVector3 torque) => ApplyAngularImpulse(torque * Time.fixedDeltaTime);
        public void AddForceAtPosition(UVector3 force, UVector3 worldPoint) => ApplyImpulseAt(force * Time.fixedDeltaTime, worldPoint);

        public void Wake() { if (!CanRead) return; var r = world.Bodies[BodyHandle.Value]; r.Awake = true; }
        public bool IsAsleep => CanRead && !world.Bodies[BodyHandle.Value].Awake;

        public void Teleport(UVector3 position, UQuaternion rotation)
        {
            if (!CanRead) return;
            var r = world.Bodies[BodyHandle.Value];
            var pose = r.Pose;
            pose.Position = position.ToBepu();
            pose.Orientation = rotation.ToBepu();
            r.Pose = pose;
            transform.SetPositionAndRotation(position, rotation);
        }

        public void SetKinematicTarget(UVector3 position, UQuaternion rotation, float dt)
        {
            if (!CanRead || motionType != BepuMotionType.Kinematic) return;
            var r = world.Bodies[BodyHandle.Value];
            var delta = MathF.Max(1e-6f, dt);
            r.Velocity.Linear = (position.ToBepu() - r.Pose.Position) / delta;
            var dq = rotation.ToBepu() * System.Numerics.Quaternion.Conjugate(r.Pose.Orientation);
            r.Velocity.Angular = AxisAngle(dq) / delta;
            r.Pose.Position = position.ToBepu();
            r.Pose.Orientation = rotation.ToBepu();
        }

        static System.Numerics.Vector3 AxisAngle(System.Numerics.Quaternion q)
        {
            if (q.W < 0f) q = -q;
            var sinSquared = q.X * q.X + q.Y * q.Y + q.Z * q.Z;
            if (sinSquared < 1e-12f) return new System.Numerics.Vector3(2f * q.X, 2f * q.Y, 2f * q.Z);
            var sinTheta = MathF.Sqrt(sinSquared);
            var theta = 2f * MathF.Atan2(sinTheta, q.W);
            var scale = theta / sinTheta;
            return new System.Numerics.Vector3(q.X * scale, q.Y * scale, q.Z * scale);
        }

        void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying || !HasBepuBody || world == null || !BepuWorld.IsInitialized) return;
            Gizmos.color = IsStatic ? Color.cyan : motionType == BepuMotionType.Kinematic ? Color.yellow : Color.white;
            if (IsStatic && StaticHandle.HasValue)
            {
                var b = world.Statics[StaticHandle.Value].BoundingBox;
                Gizmos.DrawWireCube(((b.Min + b.Max) * 0.5f).ToUnity(), (b.Max - b.Min).ToUnity());
            }
            else if (CanRead)
            {
                var b = world.Bodies[BodyHandle.Value];
                BepuUtilities.BoundingBox box;
                world.Shapes.UpdateBounds(b.Pose.Position, b.Pose.Orientation, b.Collidable.Shape, out box);
                Gizmos.DrawWireCube(((box.Min + box.Max) * 0.5f).ToUnity(), (box.Max - box.Min).ToUnity());
            }
        }
    }
}
