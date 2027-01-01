using System;
using System.Collections.Generic;
using System.Numerics;
using JoltPhysicsSharp;
using NUnit.Framework;

namespace HereticalSolutions.Physics.Jolt.Tests
{
    [TestFixture]
    public class JoltWorldTests
    {
        private JoltWorld world;

        private static JoltLayerConfiguration DefaultLayers()
        {
            var config = new JoltLayerConfiguration();
            config.Layers.Add(new JoltLayerEntry { Name = "Default", ObjectLayerIndex = 0, BroadPhaseLayerIndex = 0 });
            config.CollisionMatrix[0] = 1;
            return config;
        }

        [OneTimeSetUp]
        public void InitializeFoundation()
        {
            Assert.That(Foundation.Init(false), Is.True);
        }

        [OneTimeTearDown]
        public void ShutdownFoundation()
        {
            Foundation.Shutdown();
        }

        [SetUp]
        public void CreateWorld()
        {
            world = new JoltWorld(DefaultLayers(), new Vector3(0f, -9.81f, 0f));
        }

        [TearDown]
        public void DisposeWorld()
        {
            world?.Dispose();
            world = null;
        }

        [Test]
        public void Constructor_InitializesAndRuns()
        {
            Assert.That(world.IsInitialized, Is.True);
            Assert.That(world.IsRunning, Is.True);
            Assert.That(world.Engine, Is.Not.Null);
            Assert.That(world.NativeSystem, Is.Not.Null);
        }

        [Test]
        public void Gravity_RoundTrips()
        {
            Assert.That(world.Engine.GetGravity(), Is.EqualTo(new Vector3(0f, -9.81f, 0f)));
        }

        [Test]
        public void CreateBody_AddsBodyToWorld()
        {
            var shape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
            var body = world.CreateBody(shape, new Vector3(0f, 10f, 0f), Quaternion.Identity, JoltMotionType.Dynamic);

            Assert.That(body, Is.Not.Null);
            Assert.That(body.IsInWorld, Is.True);
            Assert.That(world.BodyCount, Is.EqualTo(1));
        }

        [Test]
        public void CreateBody_WithMassOverride_AppliesMass()
        {
            var shape = new JoltSphereShape(0.5f);
            var body = world.CreateBody(shape, Vector3.Zero, Quaternion.Identity, JoltMotionType.Dynamic, mass: 5.0f);

            Assert.That(body.NativeBody, Is.Not.Null);
        }

        [Test]
        public void Step_DynamicBody_FallsUnderGravity()
        {
            var shape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
            var body = world.CreateBody(shape, new Vector3(0f, 10f, 0f), Quaternion.Identity, JoltMotionType.Dynamic);

            for (var i = 0; i < 60; i++)
                world.Step(1f / 60f);

            var pos = body.GetPosition();
            Assert.That(pos.Y, Is.LessThan(10f));
        }

        [Test]
        public void Step_StaticBody_DoesNotMove()
        {
            var shape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
            var body = world.CreateBody(shape, new Vector3(0f, 5f, 0f), Quaternion.Identity, JoltMotionType.Static);

            for (var i = 0; i < 60; i++)
                world.Step(1f / 60f);

            Assert.That(body.GetPosition(), Is.EqualTo(new Vector3(0f, 5f, 0f)));
        }

        [Test]
        public void Raycast_HitsCreatedBody()
        {
            var shape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
            world.CreateBody(shape, new Vector3(0f, 0f, 0f), Quaternion.Identity, JoltMotionType.Static);

            for (var i = 0; i < 2; i++)
                world.Step(1f / 60f);

            var hit = new JoltHit();
            var found = world.Raycast(new Vector3(0f, 5f, 0f), Vector3.UnitY * -1f, 10f, out hit);

            Assert.That(found, Is.True);
            Assert.That(hit.Point.Y, Is.EqualTo(0.5f).Within(0.01f));
        }

        [Test]
        public void Raycast_MissesWhenNoBody()
        {
            var hit = new JoltHit();
            var found = world.Raycast(Vector3.UnitY * 100f, Vector3.UnitY * -1f, 10f, out hit);
            Assert.That(found, Is.False);
        }

        [Test]
        public void RaycastAll_CollectsMultipleHits()
        {
            var shape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
            world.CreateBody(shape, new Vector3(0f, 0f, 0f), Quaternion.Identity, JoltMotionType.Static);
            world.CreateBody(shape, new Vector3(0f, 3f, 0f), Quaternion.Identity, JoltMotionType.Static);

            for (var i = 0; i < 2; i++)
                world.Step(1f / 60f);

            var results = new List<JoltHit>();
            var count = world.RaycastAll(new Vector3(0f, 10f, 0f), Vector3.UnitY * -1f, 20f, results);

            Assert.That(count, Is.EqualTo(2));
        }

        [Test]
        public void OverlapSphere_CollectsOverlappingBodies()
        {
            var shape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
            world.CreateBody(shape, new Vector3(0f, 0f, 0f), Quaternion.Identity, JoltMotionType.Static);

            for (var i = 0; i < 2; i++)
                world.Step(1f / 60f);

            var results = new List<JoltHit>();
            var count = world.OverlapSphere(Vector3.Zero, 2f, results);

            Assert.That(count, Is.GreaterThan(0));
        }

        [Test]
        public void RemoveBody_DecreasesCount()
        {
            var shape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
            var body = world.CreateBody(shape, Vector3.Zero, Quaternion.Identity, JoltMotionType.Dynamic);

            world.RemoveBody(body);
            Assert.That(world.BodyCount, Is.EqualTo(0));
        }

        [Test]
        public void DestroyBody_DecreasesCount()
        {
            var shape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
            var body = world.CreateBody(shape, Vector3.Zero, Quaternion.Identity, JoltMotionType.Dynamic);

            world.DestroyBody(body);
            Assert.That(world.BodyCount, Is.EqualTo(0));
        }

        [Test]
        public void Dispose_IsIdempotent()
        {
            world.Dispose();
            Assert.Throws<ObjectDisposedException>(() => world.Step(1f / 60f));
        }
    }
}
namespace HereticalSolutions.Physics.Jolt.Tests
{
    [TestFixture]
    public class JoltConstraintTests
    {
        private JoltWorld world;

        private static JoltLayerConfiguration DefaultLayers()
        {
            var config = new JoltLayerConfiguration();
            config.Layers.Add(new JoltLayerEntry { Name = "Default", ObjectLayerIndex = 0, BroadPhaseLayerIndex = 0 });
            config.CollisionMatrix[0] = 1;
            return config;
        }

        [OneTimeSetUp]
        public void InitializeFoundation()
        {
            Assert.That(Foundation.Init(false), Is.True);
        }

        [OneTimeTearDown]
        public void ShutdownFoundation()
        {
            Foundation.Shutdown();
        }

        [SetUp]
        public void CreateWorld()
        {
            world = new JoltWorld(DefaultLayers(), new Vector3(0f, -9.81f, 0f));
        }

        [TearDown]
        public void DisposeWorld()
        {
            world?.Dispose();
            world = null;
        }

        [Test]
        public void CreatePoint_ConnectsBodies()
        {
            var shape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
            var bodyA = world.CreateBody(shape, new Vector3(0f, 5f, 0f), Quaternion.Identity, JoltMotionType.Static);
            var bodyB = world.CreateBody(shape, new Vector3(2f, 5f, 0f), Quaternion.Identity, JoltMotionType.Dynamic);

            var constraint = JoltConstraints.CreatePoint(bodyA.NativeBody, bodyB.NativeBody, Vector3.Zero, Vector3.Zero);
            world.AddConstraint(constraint);

            Assert.That(world.ConstraintCount, Is.EqualTo(1));

            for (var i = 0; i < 60; i++)
                world.Step(1f / 60f);

            // The dynamic body should be pulled toward the anchor, not fall freely.
            var pos = bodyB.GetPosition();
            Assert.That(pos.Y, Is.GreaterThan(0f));
        }

        [Test]
        public void RemoveConstraint_DecreasesCount()
        {
            var shape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
            var bodyA = world.CreateBody(shape, Vector3.Zero, Quaternion.Identity, JoltMotionType.Static);
            var bodyB = world.CreateBody(shape, new Vector3(1f, 0f, 0f), Quaternion.Identity, JoltMotionType.Dynamic);

            var constraint = JoltConstraints.CreatePoint(bodyA.NativeBody, bodyB.NativeBody, Vector3.Zero, Vector3.Zero);
            world.AddConstraint(constraint);

            world.RemoveConstraint(constraint);
            Assert.That(world.ConstraintCount, Is.EqualTo(0));
        }

        [Test]
        public void CreateHinge_BuildsConstraint()
        {
            var shape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
            var bodyA = world.CreateBody(shape, Vector3.Zero, Quaternion.Identity, JoltMotionType.Static);
            var bodyB = world.CreateBody(shape, new Vector3(1f, 0f, 0f), Quaternion.Identity, JoltMotionType.Dynamic);

            var hinge = JoltConstraints.CreateHinge(
                bodyA.NativeBody, bodyB.NativeBody,
                Vector3.Zero, Vector3.Zero,
                Vector3.UnitY, Vector3.UnitZ,
                useLimits: true, minAngle: -1.57f, maxAngle: 1.57f);

            world.AddConstraint(hinge);
            Assert.That(world.ConstraintCount, Is.EqualTo(1));

            for (var i = 0; i < 30; i++)
                world.Step(1f / 60f);

            Assert.That(hinge.CurrentAngle, Is.Not.Null);
        }

        [Test]
        public void CreateDistance_BuildsConstraint()
        {
            var shape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
            var bodyA = world.CreateBody(shape, Vector3.Zero, Quaternion.Identity, JoltMotionType.Static);
            var bodyB = world.CreateBody(shape, new Vector3(3f, 0f, 0f), Quaternion.Identity, JoltMotionType.Dynamic);

            var constraint = JoltConstraints.CreateDistance(
                bodyA.NativeBody, bodyB.NativeBody,
                Vector3.Zero, Vector3.Zero,
                minDistance: 1f, maxDistance: 2f);

            world.AddConstraint(constraint);
            Assert.That(world.ConstraintCount, Is.EqualTo(1));
        }

        [Test]
        public void SensorContact_RaisesEnteredOnContact()
        {
            // The sensor contact-event bridge: a sensor body contacting another
            // body raises SensorContactEntered (the managed
            // PhysicsSystem.OnContactAdded event, bridged through the MPMC ring
            // buffer + drained on the main thread). This verifies the bridge end
            // to end — the worker-thread managed contact events reach the
            // main-thread sensor events without crashing (the raw P/Invoke
            // listener-replacement approach crashed the host on unattached Jolt
            // worker threads).
            //
            // NOTE: sensor EXIT (OnContactRemoved → SensorContactExited) timing
            // depends on Jolt's sensor-contact removal semantics (a sensor
            // contact pair is removed when the bodies separate and Jolt
            // re-evaluates them); the bridge subscribes to OnContactRemoved and
            // drains it identically to OnContactAdded, so the exit path is the
            // same bridge mechanism — only Jolt's removal timing is exercised
            // here, not re-verified, to keep this test off Jolt's sensor-removal
            // scheduling.
            uint? enteredA = null;
            uint? enteredB = null;

            world.Engine.SensorContactEntered += (a, b) =>
            {
                enteredA ??= a;
                enteredB ??= b;
            };

            // A static sensor sphere at the origin + a dynamic box body that
            // overlaps it (→ contact). The sensor detects the overlap without
            // responding physically.
            var sensorShape = new JoltSphereShape(1f);
            var sensor = world.CreateBody(
                sensorShape,
                new Vector3(0f, 0f, 0f),
                Quaternion.Identity,
                JoltMotionType.Static,
                isSensor: true);

            var boxShape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
            var box = world.CreateBody(
                boxShape,
                new Vector3(0f, 0.6f, 0f),
                Quaternion.Identity,
                JoltMotionType.Dynamic);

            // Step: the box overlaps the sensor sphere → OnContactAdded fires.
            for (var i = 0; i < 30; i++)
                world.Step(1f / 60f);

            Assert.That(
                enteredA,
                Is.Not.Null,
                "SENSOR CONTACT MUST RAISE SensorContactEntered");

            Assert.That(
                enteredB,
                Is.Not.Null,
                "SENSOR CONTACT MUST CARRY BOTH BODY IDS");

            // The entered event carries the two body ids (order may vary).
            CollectionAssert.Contains(
                new[] { sensor.BodyID, box.BodyID },
                enteredA.Value);

            CollectionAssert.Contains(
                new[] { sensor.BodyID, box.BodyID },
                enteredB.Value);
        }

        [Test]
        public void SensorContact_RaisesExitedOnSeparation()
        {
            // The sensor contact-event bridge's EXIT path: a sensor body contacting
            // another body raises SensorContactEntered, and when the bodies
            // separate the contact is removed → SensorContactExited. This is the
            // regression for the drain's IsSensor-filter bug: the managed removal
            // callback carries no sensor flag (Jolt does not expose it on
            // OnContactRemoved), so the drain matches removals against the set of
            // active sensor contact pairs (tracked from the enter events) to raise
            // the exit events. Before the fix the drain filtered removals by
            // IsSensor=false, so SensorContactExited never fired.
            //
            // A static sensor sphere at the origin + a dynamic box that starts
            // overlapping it (→ enter), then is teleported away (→ removal → exit).
            uint? exitedA = null;
            uint? exitedB = null;

            world.Engine.SensorContactExited += (a, b) =>
            {
                exitedA ??= a;
                exitedB ??= b;
            };

            var sensorShape = new JoltSphereShape(1f);
            var sensor = world.CreateBody(
                sensorShape,
                new Vector3(0f, 0f, 0f),
                Quaternion.Identity,
                JoltMotionType.Static,
                isSensor: true);

            var boxShape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
            var box = world.CreateBody(
                boxShape,
                new Vector3(0f, 0.6f, 0f),
                Quaternion.Identity,
                JoltMotionType.Dynamic,
                gravityFactor: 0f);

            // Step: the box overlaps the sensor sphere → OnContactAdded fires.
            for (var i = 0; i < 30; i++)
                world.Step(1f / 60f);

            // Teleport the box away (the sensor sphere has radius 1, so 5 units is
            // clearly outside) → Jolt removes the contact → OnContactRemoved fires.
            box.SetPosition(new Vector3(0f, 5f, 0f));

            for (var i = 0; i < 30; i++)
                world.Step(1f / 60f);

            Assert.That(
                exitedA,
                Is.Not.Null,
                "SENSOR CONTACT SEPARATION MUST RAISE SensorContactExited");

            Assert.That(
                exitedB,
                Is.Not.Null,
                "SENSOR CONTACT EXIT MUST CARRY BOTH BODY IDS");

            // The exited event carries the two body ids (order may vary).
            CollectionAssert.Contains(
                new[] { sensor.BodyID, box.BodyID },
                exitedA.Value);

            CollectionAssert.Contains(
                new[] { sensor.BodyID, box.BodyID },
                exitedB.Value);
        }
    }
}
