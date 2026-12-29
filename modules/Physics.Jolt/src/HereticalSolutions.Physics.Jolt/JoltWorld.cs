using System;
using System.Collections.Generic;
using System.Numerics;
using JoltPhysicsSharp;

namespace HereticalSolutions.Physics.Jolt
{
    /// <summary>
    /// The engine-independent Jolt physics world: a running <see cref="JoltPhysicsEngine"/>
    /// simulation with rigid bodies, constraints, and narrow-phase queries composed over the
    /// landed Physics.Jolt.Primitives lifecycle and the Physics.Jolt.Queries query surface.
    /// Drive the simulation with the explicit <see cref="Step"/>/<see cref="Update"/> loop or
    /// with the engine's auto-step accumulation; every call is a plain synchronous .NET call —
    /// there is no Unity dependency and no hidden scheduler.
    /// </summary>
    public sealed class JoltWorld : IDisposable
    {
        private readonly JoltPhysicsEngine engine;
        private readonly Dictionary<uint, JoltRigidBody> bodies = new Dictionary<uint, JoltRigidBody>();
        private readonly List<Constraint> constraints = new List<Constraint>();
        private bool disposed;

        /// <summary>
        /// Creates a world and starts its simulation with the given layer configuration.
        /// The underlying Jolt Foundation and PhysicsSystem are owned by the world and are
        /// released by <see cref="Dispose"/>.
        /// </summary>
        /// <param name="layerConfiguration">The object/broad-phase layer map and collision matrix.</param>
        /// <param name="gravity">The world gravity vector applied to gravity-driven bodies.</param>
        /// <param name="maxBodies">The simulation body capacity.</param>
        /// <param name="maxBodyPairs">The broad-phase pair capacity.</param>
        /// <param name="maxContactConstraints">The contact-constraint capacity.</param>
        /// <param name="logger">Optional logger for lifecycle and error reporting.</param>
        public JoltWorld(
            JoltLayerConfiguration layerConfiguration,
            Vector3 gravity = default,
            int maxBodies = 10240,
            int maxBodyPairs = 65536,
            int maxContactConstraints = 10240,
            HereticalSolutions.Logging.ILogger logger = null)
        {
            if (layerConfiguration == null)
                throw new ArgumentNullException(nameof(layerConfiguration));

            engine = new JoltPhysicsEngine();
            engine.Initialize(logger);
            engine.SetLayerConfiguration(layerConfiguration);
            engine.StartSimulation(maxBodies, maxBodyPairs, maxContactConstraints);

            if (gravity != Vector3.Zero)
                engine.SetGravity(gravity);
        }

        /// <summary>True once the Jolt Foundation initialized successfully.</summary>
        public bool IsInitialized => engine.IsInitialized;

        /// <summary>True once the simulation is running.</summary>
        public bool IsRunning => engine.IsRunning;

        /// <summary>The underlying engine lifecycle (Foundation, PhysicsSystem, job system).</summary>
        public JoltPhysicsEngine Engine => engine;

        /// <summary>The native Jolt physics system for direct interop use.</summary>
        public PhysicsSystem NativeSystem => engine.NativeSystem;

        /// <summary>The number of rigid bodies registered in this world.</summary>
        public int BodyCount => bodies.Count;

        /// <summary>The number of constraints registered in this world.</summary>
        public int ConstraintCount => constraints.Count;

        /// <summary>
        /// Advances the simulation by one explicit step of the given duration. Use this for
        /// fixed-timestep loops; <see cref="Update"/> accumulates variable frame time instead.
        /// </summary>
        /// <param name="deltaTime">The step duration in seconds.</param>
        /// <param name="collisionSteps">The collision sub-step count per step.</param>
        public void Step(float deltaTime, int collisionSteps = 1)
        {
            ThrowIfDisposed();
            engine.ManualStep(deltaTime, collisionSteps);
        }

        /// <summary>
        /// Advances the simulation with variable frame time; when the engine's auto-step is on,
        /// the accumulated time is consumed in whole steps of the passed duration.
        /// </summary>
        /// <param name="deltaTime">The frame duration in seconds.</param>
        /// <param name="collisionSteps">The collision sub-step count per step.</param>
        public void Update(float deltaTime, int collisionSteps = 1)
        {
            ThrowIfDisposed();
            engine.Update(deltaTime, collisionSteps);
        }

        /// <summary>Creates a rigid body from a collision-shape wrapper and adds it to the world.</summary>
        /// <param name="shape">The collision shape to attach.</param>
        /// <param name="position">The initial world-space position.</param>
        /// <param name="rotation">The initial world-space rotation.</param>
        /// <param name="motionType">Static, kinematic, or dynamic motion.</param>
        /// <param name="objectLayer">The object layer index for collision filtering.</param>
        /// <param name="friction">The surface friction coefficient.</param>
        /// <param name="restitution">The bounciness coefficient.</param>
        /// <param name="linearDamping">The linear velocity damping.</param>
        /// <param name="angularDamping">The angular velocity damping.</param>
        /// <param name="gravityFactor">The per-body gravity scale.</param>
        /// <param name="isSensor">True when the body detects contacts without responding.</param>
        /// <param name="mass">The mass override in kilograms; zero or negative leaves the shape-derived mass.</param>
        /// <returns>The created rigid body.</returns>
        public JoltRigidBody CreateBody(
            IJoltCollisionShape shape,
            Vector3 position,
            Quaternion rotation,
            JoltMotionType motionType = JoltMotionType.Dynamic,
            uint objectLayer = 0,
            float friction = 0.3f,
            float restitution = 0.0f,
            float linearDamping = 0.05f,
            float angularDamping = 0.05f,
            float gravityFactor = 1.0f,
            bool isSensor = false,
            float mass = 0.0f)
        {
            ThrowIfDisposed();
            if (shape == null)
                throw new ArgumentNullException(nameof(shape));

            var nativeShape = shape.GetUnderlyingShape() as Shape;
            if (nativeShape == null)
                throw new ArgumentException("The collision shape does not wrap a native Jolt shape.", nameof(shape));

            using var creationSettings = new BodyCreationSettings(
                nativeShape,
                position,
                rotation,
                (MotionType)(int)motionType,
                new ObjectLayer(objectLayer));

            creationSettings.Friction = friction;
            creationSettings.Restitution = restitution;
            creationSettings.LinearDamping = linearDamping;
            creationSettings.AngularDamping = angularDamping;
            creationSettings.GravityFactor = gravityFactor;
            creationSettings.IsSensor = isSensor;
            creationSettings.AllowSleeping = true;

            if (mass > 0.0f && motionType != JoltMotionType.Static)
            {
                creationSettings.OverrideMassProperties = OverrideMassProperties.MassAndInertiaProvided;
                var massProperties = nativeShape.MassProperties;
                massProperties.ScaleToMass(mass);
                creationSettings.MassPropertiesOverride = massProperties;
            }

            var body = new JoltRigidBody();
            body.Create(engine, shape, position, rotation, motionType, objectLayer,
                friction, restitution, linearDamping, angularDamping, gravityFactor, isSensor);

            body.AddToWorld();
            bodies[body.BodyID] = body;
            return body;
        }

        /// <summary>Removes a body from the world (its constraints first), keeping the body object usable.</summary>
        /// <param name="body">The body to remove.</param>
        /// <returns>True when the body was registered and removed.</returns>
        public bool RemoveBody(JoltRigidBody body)
        {
            ThrowIfDisposed();
            if (body == null)
                return false;

            RemoveConstraintsOf(body);

            if (body.IsInWorld)
                body.RemoveFromWorld();

            return bodies.Remove(body.BodyID);
        }

        /// <summary>Removes a body from the world and destroys its native body.</summary>
        /// <param name="body">The body to destroy.</param>
        /// <returns>True when the body was registered and destroyed.</returns>
        public bool DestroyBody(JoltRigidBody body)
        {
            ThrowIfDisposed();
            if (body == null)
                return false;

            RemoveConstraintsOf(body);
            body.Destroy();
            return bodies.Remove(body.BodyID);
        }

        /// <summary>Creates a two-body constraint (joint) between the given bodies and adds it to the simulation.</summary>
        /// <param name="constraint">The constraint to add.</param>
        /// <returns>The added constraint.</returns>
        public Constraint AddConstraint(Constraint constraint)
        {
            ThrowIfDisposed();
            if (constraint == null)
                throw new ArgumentNullException(nameof(constraint));

            engine.NativeSystem.AddConstraint(constraint);
            constraints.Add(constraint);
            return constraint;
        }

        /// <summary>Removes a constraint from the simulation and disposes it.</summary>
        /// <param name="constraint">The constraint to remove.</param>
        /// <returns>True when the constraint was registered and removed.</returns>
        public bool RemoveConstraint(Constraint constraint)
        {
            ThrowIfDisposed();
            if (constraint == null)
                return false;

            if (!constraints.Remove(constraint))
                return false;

            engine.NativeSystem.RemoveConstraint(constraint);
            constraint.Dispose();
            return true;
        }

        /// <summary>Casts a ray through the world and returns the closest hit.</summary>
        /// <param name="origin">The ray origin.</param>
        /// <param name="direction">The ray direction.</param>
        /// <param name="maxDistance">The maximum travel distance.</param>
        /// <param name="hit">The closest hit, or the default result on a miss.</param>
        /// <returns>True when the ray hit a body.</returns>
        public bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out JoltHit hit)
        {
            ThrowIfDisposed();
            return JoltQueries.Raycast(engine.NativeSystem, origin, direction, maxDistance, out hit);
        }

        /// <summary>Casts a ray and collects every hit within the maximum distance.</summary>
        /// <param name="origin">The ray origin.</param>
        /// <param name="direction">The ray direction.</param>
        /// <param name="maxDistance">The maximum travel distance.</param>
        /// <param name="results">Receives the hits, sorted by distance.</param>
        /// <returns>The number of hits collected.</returns>
        public int RaycastAll(Vector3 origin, Vector3 direction, float maxDistance, List<JoltHit> results)
        {
            ThrowIfDisposed();
            if (results == null)
                throw new ArgumentNullException(nameof(results));

            return JoltQueries.RaycastAll(engine.NativeSystem, origin, direction, maxDistance, results);
        }

        /// <summary>Sweeps a sphere through the world and returns the closest hit.</summary>
        /// <param name="origin">The sphere center origin.</param>
        /// <param name="radius">The sphere radius.</param>
        /// <param name="direction">The sweep direction.</param>
        /// <param name="maxDistance">The maximum travel distance.</param>
        /// <param name="hit">The closest hit, or the default result on a miss.</param>
        /// <returns>True when the sweep hit a body.</returns>
        public bool SphereCast(Vector3 origin, float radius, Vector3 direction, float maxDistance, out JoltHit hit)
        {
            ThrowIfDisposed();
            return JoltQueries.SphereCast(engine.NativeSystem, origin, radius, direction, maxDistance, out hit);
        }

        /// <summary>Collects the bodies overlapping a sphere.</summary>
        /// <param name="center">The sphere center.</param>
        /// <param name="radius">The sphere radius.</param>
        /// <param name="results">Receives the overlapping bodies with contact geometry.</param>
        /// <returns>The number of bodies collected.</returns>
        public int OverlapSphere(Vector3 center, float radius, List<JoltHit> results)
        {
            ThrowIfDisposed();
            if (results == null)
                throw new ArgumentNullException(nameof(results));

            return JoltQueries.OverlapSphere(engine.NativeSystem, center, radius, results);
        }

        /// <summary>Collects the bodies containing a point.</summary>
        /// <param name="point">The query point.</param>
        /// <param name="results">Receives the body IDs containing the point.</param>
        /// <returns>The number of bodies collected.</returns>
        public int OverlapPoint(Vector3 point, List<BodyID> results)
        {
            ThrowIfDisposed();
            if (results == null)
                throw new ArgumentNullException(nameof(results));

            return JoltQueries.OverlapPoint(engine.NativeSystem, point, results);
        }

        /// <summary>Shuts the simulation down and disposes the world. Idempotent.</summary>
        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            foreach (var constraint in constraints)
                constraint.Dispose();
            constraints.Clear();

            foreach (var body in bodies.Values)
                body.Destroy();
            bodies.Clear();

            engine.Shutdown();
        }

        private void RemoveConstraintsOf(JoltRigidBody body)
        {
            if (body?.NativeBody == null)
                return;

            for (var i = constraints.Count - 1; i >= 0; i--)
            {
                var constraint = constraints[i];
                if (constraint is TwoBodyConstraint twoBody &&
                    (ReferenceEquals(twoBody.Body1, body.NativeBody) ||
                     ReferenceEquals(twoBody.Body2, body.NativeBody)))
                {
                    engine.NativeSystem.RemoveConstraint(constraint);
                    constraints.RemoveAt(i);
                    constraint.Dispose();
                }
            }
        }

        private void ThrowIfDisposed()
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(JoltWorld));
        }
    }
}