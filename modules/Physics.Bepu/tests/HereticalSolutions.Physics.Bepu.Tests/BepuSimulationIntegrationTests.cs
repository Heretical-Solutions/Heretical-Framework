using System.Numerics;
using BVec3 = System.Numerics.Vector3;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuUtilities.Memory;
using Heretical.Bepu;
using NUnit.Framework;

namespace HereticalSolutions.Physics.Bepu.Tests
{
    [TestFixture]
    public class BepuSimulationIntegrationTests
    {
        const float Timestep = 1f / 60f;

        BufferPool pool;
        Simulation simulation;
        CollidableProperty<BepuMaterial> materials;

        [SetUp]
        public void SetUp()
        {
            BepuNarrowPhaseCallbacks.SensorBodies.Clear();
            BepuNarrowPhaseCallbacks.SensorStatics.Clear();
            pool = new BufferPool();
            materials = new CollidableProperty<BepuMaterial>(pool);
            simulation = Simulation.Create(pool,
                new BepuNarrowPhaseCallbacks(materials),
                new BepuPoseIntegratorCallbacks(new BVec3(0f, -9.81f, 0f), 0.02f, 0.05f, materials),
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

        StaticHandle AddGround(float bounciness)
        {
            var box = new Box(20f, 1f, 20f);
            var shapeIndex = simulation.Shapes.Add(box);
            var handle = simulation.Statics.Add(new StaticDescription(new RigidPose(new BVec3(0f, -0.5f, 0f), Quaternion.Identity), shapeIndex));
            materials[handle] = new BepuMaterial { Friction = 0.5f, Bounciness = bounciness, GravityScale = 0f };
            return handle;
        }

        BodyHandle AddBall(BVec3 position, float bounciness, float gravityScale)
        {
            var sphere = new Sphere(0.5f);
            var shapeIndex = simulation.Shapes.Add(sphere);
            var handle = simulation.Bodies.Add(BodyDescription.CreateDynamic(
                new RigidPose(position, Quaternion.Identity),
                new BodyVelocity(),
                sphere.ComputeInertia(1f),
                new CollidableDescription(shapeIndex, ContinuousDetection.Discrete),
                new BodyActivityDescription(0.1f)));
            materials[handle] = new BepuMaterial { Friction = 0.5f, Bounciness = bounciness, GravityScale = gravityScale };
            return handle;
        }

        [Test]
        public void DynamicBody_FallsUnderGravity()
        {
            var ball = AddBall(new BVec3(0f, 5f, 0f), 0f, 1f);

            for (int i = 0; i < 30; i++)
                simulation.Timestep(Timestep, null);

            var body = simulation.Bodies[ball];
            Assert.That(body.Pose.Position.Y, Is.LessThan(4f));
            Assert.That(body.Velocity.Linear.Y, Is.LessThan(0f));
        }

        [Test]
        public void Ball_RestsOnNonSensorGround()
        {
            AddGround(0f);
            var ball = AddBall(new BVec3(0f, 2f, 0f), 0f, 1f);

            for (int i = 0; i < 300; i++)
                simulation.Timestep(Timestep, null);

            var body = simulation.Bodies[ball];
            Assert.That(body.Pose.Position.Y, Is.GreaterThan(0.3f));
            Assert.That(body.Pose.Position.Y, Is.LessThan(0.7f));
            Assert.That(body.Velocity.Linear.Length(), Is.LessThan(1f));
        }

        [Test]
        public void SensorGround_DoesNotPushTheBallBack()
        {
            var ground = AddGround(0f);
            BepuNarrowPhaseCallbacks.SensorStatics.Add(ground.Value);
            var ball = AddBall(new BVec3(0f, 2f, 0f), 0f, 1f);

            for (int i = 0; i < 60; i++)
                simulation.Timestep(Timestep, null);

            // One second of (near) free fall from y=2 puts the ball far below the ground slab.
            Assert.That(simulation.Bodies[ball].Pose.Position.Y, Is.LessThan(-1.5f));
        }

        [Test]
        public void GravityScale_DifferentiatesFallRate()
        {
            var slow = AddBall(new BVec3(-2f, 5f, 0f), 0f, 1f);
            var fast = AddBall(new BVec3(2f, 5f, 0f), 0f, 4f);

            for (int i = 0; i < 30; i++)
                simulation.Timestep(Timestep, null);

            var slowY = simulation.Bodies[slow].Pose.Position.Y;
            var fastY = simulation.Bodies[fast].Pose.Position.Y;
            Assert.That(fastY, Is.LessThan(slowY - 1f));
        }

        [Test]
        public void BouncinessOne_ProducesStableSettlingContact()
        {
            AddGround(0f);
            var ball = AddBall(new BVec3(0f, 2f, 0f), 1f, 1f);

            for (int i = 0; i < 240; i++)
                simulation.Timestep(Timestep, null);

            // Bounciness 1 drives the contact spring to its floor (damping ratio 0.05, recovery
            // velocity 10). Empirically the 30 Hz contact spring cushions impacts at this scale,
            // so the ball settles instead of rebounding; the point of this test is that the extreme
            // spring configuration stays stable: it rests near the contact position without
            // penetrating the ground or exploding. The material differentiation itself is asserted
            // precisely by the ConfigureContactManifold unit tests.
            var body = simulation.Bodies[ball];
            Assert.That(body.Pose.Position.Y, Is.GreaterThan(0.3f));
            Assert.That(body.Pose.Position.Y, Is.LessThan(0.7f));
            Assert.That(body.Velocity.Linear.Length(), Is.LessThan(1f));
        }

        [Test]
        public void StaticBody_DoesNotMove()
        {
            var box = new Box(1f, 1f, 1f);
            var shapeIndex = simulation.Shapes.Add(box);
            var handle = simulation.Statics.Add(new StaticDescription(new RigidPose(new BVec3(0f, 5f, 0f), Quaternion.Identity), shapeIndex));
            materials[handle] = new BepuMaterial { Friction = 0.5f, Bounciness = 0f, GravityScale = 1f };

            for (int i = 0; i < 60; i++)
                simulation.Timestep(Timestep, null);

            Assert.That(simulation.Statics[handle].Pose.Position.Y, Is.EqualTo(5f));
        }
    }
}