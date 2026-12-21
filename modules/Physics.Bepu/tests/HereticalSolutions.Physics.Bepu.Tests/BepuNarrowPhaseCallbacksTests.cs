using System;
using System.Numerics;
using BVec3 = System.Numerics.Vector3;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuUtilities.Memory;
using Heretical.Bepu;
using NUnit.Framework;

namespace HereticalSolutions.Physics.Bepu.Tests
{
    [TestFixture]
    public class BepuNarrowPhaseCallbacksTests
    {
        BufferPool pool;
        Simulation simulation;
        CollidableProperty<BepuMaterial> materials;
        BepuNarrowPhaseCallbacks callbacks;

        [SetUp]
        public void SetUp()
        {
            BepuNarrowPhaseCallbacks.SensorBodies.Clear();
            BepuNarrowPhaseCallbacks.SensorStatics.Clear();
            pool = new BufferPool();
            materials = new CollidableProperty<BepuMaterial>(pool);
            callbacks = new BepuNarrowPhaseCallbacks(materials);
            simulation = Simulation.Create(pool, callbacks,
                new BepuPoseIntegratorCallbacks(BVec3.UnitY, 0f, 0f, materials),
                new SolveDescription(8, 1));
        }

        [TearDown]
        public void TearDown()
        {
            BepuNarrowPhaseCallbacks.SensorBodies.Clear();
            BepuNarrowPhaseCallbacks.SensorStatics.Clear();
            simulation.Dispose();
            pool.Clear();
        }

        BodyHandle AddDynamicBody(BVec3 position, BepuMaterial material)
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
            materials[handle] = material;
            return handle;
        }

        StaticHandle AddStatic(BVec3 position, BepuMaterial material)
        {
            var box = new Box(20f, 1f, 20f);
            var shapeIndex = simulation.Shapes.Add(box);
            var handle = simulation.Statics.Add(new StaticDescription(new RigidPose(position, Quaternion.Identity), shapeIndex));
            materials[handle] = material;
            return handle;
        }

        [Test]
        public void AllowContactGeneration_DynamicAgainstStatic_IsAllowed()
        {
            var dynamic = new CollidableReference(CollidableMobility.Dynamic, new BodyHandle(0));
            var staticRef = new CollidableReference(new StaticHandle(0));
            float speculativeMargin = 0f;

            Assert.That(callbacks.AllowContactGeneration(0, dynamic, staticRef, ref speculativeMargin), Is.True);
        }

        [Test]
        public void AllowContactGeneration_DynamicAgainstDynamic_IsAllowed()
        {
            var a = new CollidableReference(CollidableMobility.Dynamic, new BodyHandle(0));
            var b = new CollidableReference(CollidableMobility.Dynamic, new BodyHandle(1));
            float speculativeMargin = 0f;

            Assert.That(callbacks.AllowContactGeneration(0, a, b, ref speculativeMargin), Is.True);
        }

        [Test]
        public void AllowContactGeneration_StaticAgainstStatic_IsSkipped()
        {
            var a = new CollidableReference(new StaticHandle(0));
            var b = new CollidableReference(new StaticHandle(1));
            float speculativeMargin = 0f;

            Assert.That(callbacks.AllowContactGeneration(0, a, b, ref speculativeMargin), Is.False);
        }

        [Test]
        public void AllowContactGeneration_KinematicAgainstStatic_IsSkipped()
        {
            var kinematic = new CollidableReference(CollidableMobility.Kinematic, new BodyHandle(0));
            var staticRef = new CollidableReference(new StaticHandle(0));
            float speculativeMargin = 0f;

            Assert.That(callbacks.AllowContactGeneration(0, kinematic, staticRef, ref speculativeMargin), Is.False);
        }

        [Test]
        public void AllowContactGeneration_KinematicAgainstKinematic_IsSkipped()
        {
            var a = new CollidableReference(CollidableMobility.Kinematic, new BodyHandle(0));
            var b = new CollidableReference(CollidableMobility.Kinematic, new BodyHandle(1));
            float speculativeMargin = 0f;

            Assert.That(callbacks.AllowContactGeneration(0, a, b, ref speculativeMargin), Is.False);
        }

        [Test]
        public void AllowContactGeneration_PairOverload_AlwaysAllows()
        {
            var pair = new CollidablePair(
                new CollidableReference(new StaticHandle(1)),
                new CollidableReference(new StaticHandle(2)));

            Assert.That(callbacks.AllowContactGeneration(0, pair, 0, 0), Is.True);
        }

        [Test]
        public void ConfigureContactManifold_PairMaterial_ComputedFromBothMaterials()
        {
            var body = AddDynamicBody(BVec3.UnitY * 5f, new BepuMaterial { Friction = 0.25f, Bounciness = 0.2f, GravityScale = 1f });
            var ground = AddStatic(BVec3.Zero, new BepuMaterial { Friction = 1f, Bounciness = 0.5f, GravityScale = 0f });
            var pair = new CollidablePair(new CollidableReference(CollidableMobility.Dynamic, body), new CollidableReference(ground));
            ConvexContactManifold manifold = default;
            PairMaterialProperties pairMaterial;

            var generated = callbacks.ConfigureContactManifold(0, pair, ref manifold, out pairMaterial);

            Assert.That(generated, Is.True);
            Assert.That(pairMaterial.FrictionCoefficient, Is.EqualTo(MathF.Sqrt(0.25f)).Within(1e-6f));
            // dampingRatio = 1 - clamp01(max(0.2, 0.5)) = 0.5; spring damping = max(0.05, 0.5) = 0.5
            Assert.That(pairMaterial.MaximumRecoveryVelocity, Is.EqualTo(6f).Within(1e-6f));
            Assert.That(pairMaterial.SpringSettings.Frequency, Is.EqualTo(30f).Within(1e-4f));
            Assert.That(pairMaterial.SpringSettings.DampingRatio, Is.EqualTo(0.5f).Within(1e-6f));
        }

        [Test]
        public void ConfigureContactManifold_BouncinessAboveOne_SpringDampingClampedToFloor()
        {
            var body = AddDynamicBody(BVec3.UnitY * 5f, new BepuMaterial { Friction = 1f, Bounciness = 1.5f, GravityScale = 1f });
            var ground = AddStatic(BVec3.Zero, new BepuMaterial { Friction = 1f, Bounciness = 0.3f, GravityScale = 0f });
            var pair = new CollidablePair(new CollidableReference(CollidableMobility.Dynamic, body), new CollidableReference(ground));
            ConvexContactManifold manifold = default;
            PairMaterialProperties pairMaterial;

            var generated = callbacks.ConfigureContactManifold(0, pair, ref manifold, out pairMaterial);

            Assert.That(generated, Is.True);
            // clamp01(max(1.5, 0.3)) = 1 -> dampingRatio 0 -> spring damping floor 0.05
            Assert.That(pairMaterial.SpringSettings.DampingRatio, Is.EqualTo(0.05f).Within(1e-6f));
            // The recovery velocity uses the unclamped maximum: 2 + 8 * 1.5 = 14
            Assert.That(pairMaterial.MaximumRecoveryVelocity, Is.EqualTo(14f).Within(1e-6f));
        }

        [Test]
        public void ConfigureContactManifold_NegativeBounciness_ClampedToZero()
        {
            var body = AddDynamicBody(BVec3.UnitY * 5f, new BepuMaterial { Friction = 1f, Bounciness = -0.5f, GravityScale = 1f });
            var ground = AddStatic(BVec3.Zero, new BepuMaterial { Friction = 1f, Bounciness = -0.2f, GravityScale = 0f });
            var pair = new CollidablePair(new CollidableReference(CollidableMobility.Dynamic, body), new CollidableReference(ground));
            ConvexContactManifold manifold = default;
            PairMaterialProperties pairMaterial;

            var generated = callbacks.ConfigureContactManifold(0, pair, ref manifold, out pairMaterial);

            Assert.That(generated, Is.True);
            // clamp01(max(-0.5, -0.2)) = 0 -> dampingRatio 1 (critically damped)
            Assert.That(pairMaterial.SpringSettings.DampingRatio, Is.EqualTo(1f).Within(1e-6f));
            // The recovery velocity uses the unclamped maximum: 2 + 8 * (-0.2) = 0.4
            Assert.That(pairMaterial.MaximumRecoveryVelocity, Is.EqualTo(0.4f).Within(1e-6f));
        }

        [Test]
        public void ConfigureContactManifold_SensorBody_SkipsConstraintButStillComputesPairMaterial()
        {
            var body = AddDynamicBody(BVec3.UnitY * 5f, new BepuMaterial { Friction = 0.5f, Bounciness = 0f, GravityScale = 1f });
            var ground = AddStatic(BVec3.Zero, new BepuMaterial { Friction = 0.5f, Bounciness = 0f, GravityScale = 0f });
            BepuNarrowPhaseCallbacks.SensorBodies.Add(body.Value);
            var pair = new CollidablePair(new CollidableReference(CollidableMobility.Dynamic, body), new CollidableReference(ground));
            ConvexContactManifold manifold = default;
            PairMaterialProperties pairMaterial;

            var generated = callbacks.ConfigureContactManifold(0, pair, ref manifold, out pairMaterial);

            Assert.That(generated, Is.False);
            Assert.That(pairMaterial.FrictionCoefficient, Is.EqualTo(0.5f).Within(1e-6f));
        }

        [Test]
        public void ConfigureContactManifold_SensorStatic_SkipsConstraint()
        {
            var body = AddDynamicBody(BVec3.UnitY * 5f, new BepuMaterial { Friction = 0.5f, Bounciness = 0f, GravityScale = 1f });
            var ground = AddStatic(BVec3.Zero, new BepuMaterial { Friction = 0.5f, Bounciness = 0f, GravityScale = 0f });
            BepuNarrowPhaseCallbacks.SensorStatics.Add(ground.Value);
            var pair = new CollidablePair(new CollidableReference(CollidableMobility.Dynamic, body), new CollidableReference(ground));
            ConvexContactManifold manifold = default;
            PairMaterialProperties pairMaterial;

            Assert.That(callbacks.ConfigureContactManifold(0, pair, ref manifold, out pairMaterial), Is.False);
        }

        [Test]
        public void ConfigureContactManifold_UnrelatedSensor_DoesNotSkipThePair()
        {
            var body = AddDynamicBody(BVec3.UnitY * 5f, new BepuMaterial { Friction = 0.5f, Bounciness = 0f, GravityScale = 1f });
            var ground = AddStatic(BVec3.Zero, new BepuMaterial { Friction = 0.5f, Bounciness = 0f, GravityScale = 0f });
            var unrelated = AddDynamicBody(new BVec3(50f, 50f, 50f), new BepuMaterial { Friction = 0.5f, Bounciness = 0f, GravityScale = 1f });
            BepuNarrowPhaseCallbacks.SensorBodies.Add(unrelated.Value);
            var pair = new CollidablePair(new CollidableReference(CollidableMobility.Dynamic, body), new CollidableReference(ground));
            ConvexContactManifold manifold = default;
            PairMaterialProperties pairMaterial;

            Assert.That(callbacks.ConfigureContactManifold(0, pair, ref manifold, out pairMaterial), Is.True);
        }

        [Test]
        public void ConfigureContactManifold_ConvexOverload_AlwaysAllows()
        {
            var pair = new CollidablePair(
                new CollidableReference(new StaticHandle(0)),
                new CollidableReference(new StaticHandle(1)));
            ConvexContactManifold manifold = default;

            Assert.That(callbacks.ConfigureContactManifold(0, pair, 0, 0, ref manifold), Is.True);
        }

        [Test]
        public void Initialize_MaterialsAreReadableThroughTheSimulation()
        {
            var body = AddDynamicBody(BVec3.Zero, new BepuMaterial { Friction = 0.7f, Bounciness = 0.1f, GravityScale = 3f });

            var read = materials[body];

            Assert.That(read.Friction, Is.EqualTo(0.7f));
            Assert.That(read.Bounciness, Is.EqualTo(0.1f));
            Assert.That(read.GravityScale, Is.EqualTo(3f));
        }

        [Test]
        public void Dispose_DoesNotThrow()
        {
            Assert.That(() => callbacks.Dispose(), Throws.Nothing);
        }
    }
}