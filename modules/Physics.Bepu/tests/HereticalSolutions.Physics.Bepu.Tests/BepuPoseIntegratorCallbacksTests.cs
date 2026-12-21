using System;
using System.Numerics;
using BVec3 = System.Numerics.Vector3;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuUtilities;
using BepuUtilities.Memory;
using Heretical.Bepu;
using NUnit.Framework;

namespace HereticalSolutions.Physics.Bepu.Tests
{
    [TestFixture]
    public class BepuPoseIntegratorCallbacksTests
    {
        BufferPool pool;
        Simulation simulation;
        CollidableProperty<BepuMaterial> materials;
        BepuPoseIntegratorCallbacks callbacks;
        BodyHandle body;

        [SetUp]
        public void SetUp()
        {
            pool = new BufferPool();
            materials = new CollidableProperty<BepuMaterial>(pool);
            callbacks = new BepuPoseIntegratorCallbacks(new BVec3(0f, -9.81f, 0f), 0f, 0f, materials);
            simulation = Simulation.Create(pool,
                new BepuNarrowPhaseCallbacks(materials), callbacks,
                new SolveDescription(8, 1));
            // Simulation.Create initialized the engine's internal copy of the callbacks struct;
            // the instance driven directly by these tests needs the same initialization.
            callbacks.Initialize(simulation);
            body = AddDynamicBox(BVec3.Zero, 1f);
        }

        [TearDown]
        public void TearDown()
        {
            simulation.Dispose();
            pool.Clear();
        }

        BodyHandle AddDynamicBox(BVec3 position, float gravityScale)
        {
            var box = new Box(1f, 1f, 1f);
            var shapeIndex = simulation.Shapes.Add(box);
            var description = BodyDescription.CreateDynamic(
                new RigidPose(position, Quaternion.Identity),
                new BodyVelocity(),
                box.ComputeInertia(1f),
                new CollidableDescription(shapeIndex, ContinuousDetection.Discrete),
                new BodyActivityDescription(0.1f));
            var handle = simulation.Bodies.Add(description);
            materials[handle] = new BepuMaterial { Friction = 0.5f, Bounciness = 0f, GravityScale = gravityScale };
            return handle;
        }

        int FindActiveIndex(BodyHandle handle)
        {
            var activeSet = simulation.Bodies.ActiveSet;
            for (int index = 0; index < activeSet.Count; index++)
            {
                if (activeSet.IndexToHandle[index].Value == handle.Value)
                    return index;
            }
            Assert.Fail("Body handle was not found in the active set.");
            return -1;
        }

        BodyVelocityWide IntegrateOnce(float dt, BVec3 initialLinear = default, BVec3 initialAngular = default)
        {
            int index = FindActiveIndex(body);
            Span<int> indices = stackalloc int[Vector<int>.Count];
            indices[0] = index;
            for (int lane = 1; lane < Vector<int>.Count; lane++)
                indices[lane] = -1;
            var bodyIndices = new Vector<int>(indices);
            var integrationMask = Vector.OnesComplement(default(Vector<int>));
            var dtVector = new Vector<float>(dt);
            var velocity = new BodyVelocityWide();
            if (initialLinear != default)
            {
                Span<float> lane = stackalloc float[Vector<float>.Count];
                lane[0] = initialLinear.X;
                velocity.Linear.X = new Vector<float>(lane);
                lane[0] = initialLinear.Y;
                velocity.Linear.Y = new Vector<float>(lane);
                lane[0] = initialLinear.Z;
                velocity.Linear.Z = new Vector<float>(lane);
            }
            if (initialAngular != default)
            {
                Span<float> lane = stackalloc float[Vector<float>.Count];
                lane[0] = initialAngular.X;
                velocity.Angular.X = new Vector<float>(lane);
                lane[0] = initialAngular.Y;
                velocity.Angular.Y = new Vector<float>(lane);
                lane[0] = initialAngular.Z;
                velocity.Angular.Z = new Vector<float>(lane);
            }
            callbacks.PrepareForIntegration(dt);
            callbacks.IntegrateVelocity(bodyIndices, default(Vector3Wide), default(QuaternionWide), default(BodyInertiaWide),
                integrationMask, 0, dtVector, ref velocity);
            return velocity;
        }

        [Test]
        public void AngularIntegrationMode_IsNonconserving()
        {
            Assert.That(callbacks.AngularIntegrationMode, Is.EqualTo(AngularIntegrationMode.Nonconserving));
        }

        [Test]
        public void AllowSubstepsForUnconstrainedBodies_IsFalse()
        {
            Assert.That(callbacks.AllowSubstepsForUnconstrainedBodies, Is.False);
        }

        [Test]
        public void IntegrateVelocityForKinematics_IsFalse()
        {
            Assert.That(callbacks.IntegrateVelocityForKinematics, Is.False);
        }

        [Test]
        public void IntegrateVelocity_GravityIsIntegratedScaledByDt()
        {
            var velocity = IntegrateOnce(0.02f);

            Assert.That(velocity.Linear.Y[0], Is.EqualTo(-9.81f * 0.02f).Within(1e-7f));
            Assert.That(velocity.Linear.X[0], Is.EqualTo(0f).Within(1e-7f));
            Assert.That(velocity.Linear.Z[0], Is.EqualTo(0f).Within(1e-7f));
        }

        [Test]
        public void IntegrateVelocity_PerBodyGravityScaleIsAppliedPerLane()
        {
            materials[body].GravityScale = 2f;

            var velocity = IntegrateOnce(0.02f);

            Assert.That(velocity.Linear.Y[0], Is.EqualTo(-9.81f * 0.02f * 2f).Within(1e-7f));
        }

        [Test]
        public void IntegrateVelocity_CustomGravityVectorIsRespected()
        {
            callbacks.Gravity = new BVec3(0f, -1f, 0f);

            var velocity = IntegrateOnce(0.5f);

            Assert.That(velocity.Linear.Y[0], Is.EqualTo(-0.5f).Within(1e-7f));
        }

        [Test]
        public void IntegrateVelocity_LinearDampingDecaysVelocityAfterGravity()
        {
            callbacks.LinearDamping = 1f;

            var velocity = IntegrateOnce(0.1f, new BVec3(10f, 0f, 0f));

            var decay = 1f / (1f + 1f * 0.1f);
            Assert.That(velocity.Linear.X[0], Is.EqualTo(10f * decay).Within(1e-6f));
            Assert.That(velocity.Linear.Y[0], Is.EqualTo(-9.81f * 0.1f * decay).Within(1e-6f));
        }

        [Test]
        public void IntegrateVelocity_AngularDampingDecaysAngularVelocity()
        {
            callbacks.AngularDamping = 2f;

            var velocity = IntegrateOnce(0.05f, default, new BVec3(0f, 0f, 5f));

            var decay = 1f / (1f + 2f * 0.05f);
            Assert.That(velocity.Angular.Z[0], Is.EqualTo(5f * decay).Within(1e-6f));
            // Linear gravity still applies (no linear damping configured)
            Assert.That(velocity.Linear.Y[0], Is.EqualTo(-9.81f * 0.05f).Within(1e-6f));
        }

        [Test]
        public void IntegrateVelocity_ZeroDampingPreservesInitialVelocityPlusGravity()
        {
            var velocity = IntegrateOnce(0.1f, new BVec3(3f, 0f, 0f));

            Assert.That(velocity.Linear.X[0], Is.EqualTo(3f).Within(1e-7f));
            Assert.That(velocity.Linear.Y[0], Is.EqualTo(-9.81f * 0.1f).Within(1e-7f));
        }

        [Test]
        public void IntegrateVelocity_MultipleLanesEachUseTheirOwnGravityScale()
        {
            var other = AddDynamicBox(new BVec3(10f, 0f, 0f), 3f);

            int firstIndex = FindActiveIndex(body);
            int secondIndex = FindActiveIndex(other);
            Span<int> indices = stackalloc int[Vector<int>.Count];
            indices[0] = firstIndex;
            indices[1] = secondIndex;
            for (int lane = 2; lane < Vector<int>.Count; lane++)
                indices[lane] = -1;
            var bodyIndices = new Vector<int>(indices);
            var integrationMask = Vector.OnesComplement(default(Vector<int>));
            float dt = 0.02f;
            var velocity = new BodyVelocityWide();

            callbacks.PrepareForIntegration(dt);
            callbacks.IntegrateVelocity(bodyIndices, default(Vector3Wide), default(QuaternionWide), default(BodyInertiaWide),
                integrationMask, 0, new Vector<float>(dt), ref velocity);

            Assert.That(velocity.Linear.Y[0], Is.EqualTo(-9.81f * dt * 1f).Within(1e-7f));
            Assert.That(velocity.Linear.Y[1], Is.EqualTo(-9.81f * dt * 3f).Within(1e-7f));
        }
    }
}