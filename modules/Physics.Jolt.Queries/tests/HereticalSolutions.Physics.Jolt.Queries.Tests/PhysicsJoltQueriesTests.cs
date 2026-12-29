using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using HereticalSolutions.Physics.Jolt;
using JoltPhysicsSharp;
using NUnit.Framework;

namespace HereticalSolutions.Physics.Jolt.Queries.Tests
{
    [TestFixture]
    public class JoltQueriesContractSurfaceTests
    {
        [Test]
        public void Assembly_ExposesExactlyTheExpectedPublicTypesInOneNamespace()
        {
            var expected = new[]
            {
                "JoltHit",
                "JoltQueries",
                "JoltShapeDef",
                "JoltShapeKind",
            };

            var exported = typeof(JoltQueries).Assembly.GetExportedTypes();

            Assert.That(exported.Select(type => type.Name).OrderBy(name => name, StringComparer.Ordinal), Is.EqualTo(expected.OrderBy(name => name, StringComparer.Ordinal)));
            Assert.That(exported, Has.All.Property("Namespace").EqualTo("HereticalSolutions.Physics.Jolt"));
            Assert.That(exported.Select(type => type.Name), Has.None.Match("V[0-9]+$"));
        }

        [Test]
        public void JoltHit_CarriesTheQueryResultFields()
        {
            var type = typeof(JoltHit);
            Assert.That(type.IsValueType, Is.True);

            var expected = new (string Name, Type FieldType)[]
            {
                ("BodyID", typeof(BodyID)),
                ("Point", typeof(Vector3)),
                ("Normal", typeof(Vector3)),
                ("Distance", typeof(float)),
                ("Fraction", typeof(float)),
                ("PenetrationDepth", typeof(float)),
                ("SubShapeID2", typeof(uint)),
            };

            foreach (var (name, fieldType) in expected)
            {
                var field = type.GetField(name);
                Assert.That(field, Is.Not.Null);
                Assert.That(field.FieldType, Is.EqualTo(fieldType));
            }

            var isValid = type.GetProperty("IsValid");
            Assert.That(isValid, Is.Not.Null);
            Assert.That(isValid.PropertyType, Is.EqualTo(typeof(bool)));
        }

        [Test]
        public void ShapeKind_CoversTheEngineIndependentKinds()
        {
            var expected = new[]
            {
                "Box",
                "Sphere",
                "Capsule",
                "Cylinder",
                "TaperedCapsule",
                "TaperedCylinder",
                "Plane",
                "ConvexHull",
                "TriangleMesh",
            };

            var names = Enum.GetNames(typeof(JoltShapeKind));

            Assert.That(names.OrderBy(name => name, StringComparer.Ordinal), Is.EqualTo(expected.OrderBy(name => name, StringComparer.Ordinal)));
            Assert.That(names, Has.None.EqualTo("FromUnityCollider"));
            Assert.That(names, Has.None.EqualTo("CompoundFromChildren"));
        }

        [Test]
        public void ShapeDef_ExposesTheSourceDefaults()
        {
            var def = new JoltShapeDef();

            Assert.That(def.kind, Is.EqualTo(JoltShapeKind.Box));
            Assert.That(def.halfSize, Is.EqualTo(new Vector3(0.5f, 0.5f, 0.5f)));
            Assert.That(def.radius, Is.EqualTo(0.5f));
            Assert.That(def.halfHeight, Is.EqualTo(0.5f));
            Assert.That(def.topRadius, Is.EqualTo(0.5f));
            Assert.That(def.bottomRadius, Is.EqualTo(0.5f));
            Assert.That(def.convexRadius, Is.EqualTo(0.05f));
            Assert.That(def.planeNormal, Is.EqualTo(Vector3.UnitY));
            Assert.That(def.planeDistance, Is.EqualTo(0f));
            Assert.That(def.planeHalfExtent, Is.EqualTo(500f));
            Assert.That(def.hullPoints, Is.Null);
            Assert.That(def.meshVertices, Is.Null);
            Assert.That(def.meshTriangles, Is.Null);

            Assert.That(typeof(JoltShapeDef).IsDefined(typeof(SerializableAttribute), false), Is.True);
        }

        [Test]
        public void Queries_ExposeTheEngineIndependentSignatures()
        {
            var queries = typeof(JoltQueries);
            Assert.That(queries.IsAbstract && queries.IsSealed, Is.True);

            var publicStatic = queries.GetMethods(BindingFlags.Public | BindingFlags.Static);
            Assert.That(publicStatic.Length, Is.EqualTo(7));

            AssertSignature(queries.GetMethod("Raycast"), typeof(bool), new[]
            {
                typeof(PhysicsSystem), typeof(Vector3), typeof(Vector3), typeof(float), typeof(JoltHit),
            });
            AssertSignature(queries.GetMethod("RaycastAll"), typeof(int), new[]
            {
                typeof(PhysicsSystem), typeof(Vector3), typeof(Vector3), typeof(float), typeof(List<JoltHit>),
            });
            AssertSignature(queries.GetMethod("SphereCast"), typeof(bool), new[]
            {
                typeof(PhysicsSystem), typeof(Vector3), typeof(float), typeof(Vector3), typeof(float), typeof(JoltHit),
            });
            AssertSignature(queries.GetMethod("BoxCast"), typeof(bool), new[]
            {
                typeof(PhysicsSystem), typeof(Vector3), typeof(Vector3), typeof(Quaternion), typeof(Vector3), typeof(float), typeof(JoltHit),
            });
            AssertSignature(queries.GetMethod("CapsuleCast"), typeof(bool), new[]
            {
                typeof(PhysicsSystem), typeof(Vector3), typeof(Vector3), typeof(float), typeof(Vector3), typeof(float), typeof(JoltHit),
            });
            AssertSignature(queries.GetMethod("OverlapPoint"), typeof(int), new[]
            {
                typeof(PhysicsSystem), typeof(Vector3), typeof(List<BodyID>),
            });
            AssertSignature(queries.GetMethod("OverlapSphere"), typeof(int), new[]
            {
                typeof(PhysicsSystem), typeof(Vector3), typeof(float), typeof(List<JoltHit>),
            });
        }

        [Test]
        public void Queries_WithNullSystem_AreSafeNoOps()
        {
            var hits = new List<JoltHit>();
            var bodies = new List<BodyID>();

            Assert.DoesNotThrow(() =>
            {
                Assert.That(JoltQueries.Raycast(null, Vector3.Zero, Vector3.UnitY, 10f, out var hit), Is.False);
                Assert.That(hit.BodyID.ID, Is.EqualTo(0u));

                Assert.That(JoltQueries.RaycastAll(null, Vector3.Zero, Vector3.UnitY, 10f, hits), Is.EqualTo(0));
                Assert.That(JoltQueries.SphereCast(null, Vector3.Zero, 1f, Vector3.UnitY, 10f, out hit), Is.False);
                Assert.That(JoltQueries.BoxCast(null, Vector3.Zero, Vector3.One, Quaternion.Identity, Vector3.UnitY, 10f, out hit), Is.False);
                Assert.That(JoltQueries.CapsuleCast(null, Vector3.Zero, Vector3.One, 1f, Vector3.UnitY, 10f, out hit), Is.False);

                Assert.That(JoltQueries.OverlapPoint(null, Vector3.Zero, bodies), Is.EqualTo(0));
                Assert.That(JoltQueries.OverlapSphere(null, Vector3.Zero, 1f, hits), Is.EqualTo(0));

                Assert.That(hits, Is.Empty);
                Assert.That(bodies, Is.Empty);
            });
        }

        [Test]
        public void DependencyClosure_ReferencesOnlyTheDeclaredPackages()
        {
            var references = typeof(JoltQueries).Assembly
                .GetReferencedAssemblies()
                .Select(reference => reference.Name)
                .ToArray();

            var firstParty = references
                .Where(name => name.StartsWith("HereticalSolutions.", StringComparison.Ordinal))
                .ToArray();
            Assert.That(firstParty, Is.Empty);

            var thirdParty = references
                .Where(name =>
                    !name.StartsWith("HereticalSolutions.", StringComparison.Ordinal) &&
                    !name.StartsWith("System.", StringComparison.Ordinal) &&
                    name != "netstandard" &&
                    name != "mscorlib")
                .ToArray();

            Assert.That(thirdParty, Is.EquivalentTo(new[] { "JoltPhysicsSharp" }));
            Assert.That(references, Has.None.Match("Unity"));
        }

        private static void AssertSignature(MethodInfo method, Type returnType, Type[] parameterTypes)
        {
            Assert.That(method, Is.Not.Null);
            Assert.That(method.IsStatic, Is.True);
            Assert.That(method.ReturnType, Is.EqualTo(returnType));

            var parameters = method.GetParameters();
            Assert.That(parameters.Length, Is.EqualTo(parameterTypes.Length));
            for (var i = 0; i < parameterTypes.Length; i++)
            {
                var parameterType = parameters[i].ParameterType;
                if (parameterType.IsByRef)
                    parameterType = parameterType.GetElementType();
                Assert.That(parameterType, Is.EqualTo(parameterTypes[i]));
                Assert.That(parameters[i].IsOut, Is.EqualTo(i == parameterTypes.Length - 1 && returnType != typeof(int)));
            }
        }
    }

    [TestFixture]
    public class JoltQueriesNativeTests
    {
        private JobSystemThreadPool jobs;
        private TempAllocator tempAllocator;
        private PhysicsSystem system;
        private List<Shape> shapes;

        private BodyID groundId;
        private BodyID pillarId;
        private BodyID secondPillarId;
        private BodyID sphereId;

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
        public void CreateScene()
        {
            jobs = new JobSystemThreadPool();
            tempAllocator = TempAllocator.CreateDefault();

            var pairFilter = new ObjectLayerPairFilterTable(1);
            pairFilter.EnableCollision(new ObjectLayer(0), new ObjectLayer(0));
            var broadPhase = new BroadPhaseLayerInterfaceTable(1, 1);
            broadPhase.MapObjectToBroadPhaseLayer(new ObjectLayer(0), new BroadPhaseLayer(0));
            var objectVsBroadPhase = new ObjectVsBroadPhaseLayerFilterTable(broadPhase, 1, pairFilter, 1);

            system = new PhysicsSystem(new PhysicsSystemSettings
            {
                MaxBodies = 32,
                MaxBodyPairs = 64,
                MaxContactConstraints = 64,
                ObjectLayerPairFilter = pairFilter,
                BroadPhaseLayerInterface = broadPhase,
                ObjectVsBroadPhaseLayerFilter = objectVsBroadPhase,
            });

            shapes = new List<Shape>();

            // Ground: top surface at y = 0, spanning x/z -5..5.
            groundId = AddBox(new Vector3(5f, 0.5f, 5f), new Vector3(0f, -0.5f, 0f));
            // Pillar: x 3.5..4.5, y 0..2, z -0.5..0.5.
            pillarId = AddBox(new Vector3(0.5f, 1f, 0.5f), new Vector3(4f, 1f, 0f));
            // Second pillar for multi-hit queries: x 6.5..7.5.
            secondPillarId = AddBox(new Vector3(0.5f, 1f, 0.5f), new Vector3(7f, 1f, 0f));
            // Static sphere off the query paths: x 1.5..2.5, y 2.5..3.5, z 1.5..2.5.
            sphereId = AddSphere(0.5f, new Vector3(2f, 3f, 2f));

            system.Update(1f / 60f, 1, tempAllocator, jobs);
        }

        [TearDown]
        public void DisposeScene()
        {
            system?.Dispose();
            system = null;
            jobs?.Dispose();
            jobs = null;
            tempAllocator?.Dispose();
            tempAllocator = null;

            foreach (var shape in shapes)
                shape?.Dispose();
            shapes.Clear();
        }

        [Test]
        public void Raycast_DownOntoGround_HitsWithNormalAndGeometry()
        {
            var hit = new JoltHit();

            var found = JoltQueries.Raycast(system, new Vector3(0f, 5f, 0f), Vector3.UnitY * -1f, 10f, out hit);

            Assert.That(found, Is.True);
            Assert.That(hit.IsValid, Is.True);
            Assert.That(hit.BodyID.ID, Is.EqualTo(groundId.ID));
            Assert.That(hit.Fraction, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(hit.Distance, Is.EqualTo(5f).Within(0.001f));
            Assert.That(hit.Point, Is.EqualTo(new Vector3(0f, 0f, 0f)).Within(0.001f));
            Assert.That(hit.Normal, Is.EqualTo(Vector3.UnitY).Within(0.001f));
        }

        [Test]
        public void Raycast_IntoEmptySpace_Misses()
        {
            var found = JoltQueries.Raycast(system, new Vector3(0f, 5f, 0f), Vector3.UnitY, 100f, out var hit);

            Assert.That(found, Is.False);
            Assert.That(hit.BodyID.ID, Is.EqualTo(0u));
        }

        [Test]
        public void Raycast_AlongX_HitsPillarWithFaceNormal()
        {
            var found = JoltQueries.Raycast(system, new Vector3(0f, 1f, 0f), Vector3.UnitX, 10f, out var hit);

            Assert.That(found, Is.True);
            Assert.That(hit.BodyID.ID, Is.EqualTo(pillarId.ID));
            Assert.That(hit.Fraction, Is.EqualTo(0.35f).Within(0.001f));
            Assert.That(hit.Point.X, Is.EqualTo(3.5f).Within(0.001f));
            Assert.That(hit.Normal, Is.EqualTo(Vector3.UnitX * -1f).Within(0.001f));
        }

        [Test]
        public void RaycastAll_ThroughTwoPillars_ReturnsSortedHits()
        {
            var hits = new List<JoltHit>();

            var count = JoltQueries.RaycastAll(system, new Vector3(0f, 1f, 0f), Vector3.UnitX, 10f, hits);

            Assert.That(count, Is.EqualTo(2));
            Assert.That(hits[0].BodyID.ID, Is.EqualTo(pillarId.ID));
            Assert.That(hits[1].BodyID.ID, Is.EqualTo(secondPillarId.ID));
            Assert.That(hits[0].Fraction, Is.LessThan(hits[1].Fraction));
            Assert.That(hits[0].Fraction, Is.EqualTo(0.35f).Within(0.001f));
            Assert.That(hits[1].Fraction, Is.EqualTo(0.65f).Within(0.001f));
        }

        [Test]
        public void SphereCast_TowardPillar_HitsAtExpectedFraction()
        {
            // Sphere radius 0.25 at (0,1,0): leading edge x = 0.25; pillar face at x = 3.5 -> travel 3.25 of 10.
            var found = JoltQueries.SphereCast(system, new Vector3(0f, 1f, 0f), 0.25f, Vector3.UnitX, 10f, out var hit);

            Assert.That(found, Is.True);
            Assert.That(hit.BodyID.ID, Is.EqualTo(pillarId.ID));
            Assert.That(hit.Fraction, Is.EqualTo(0.325f).Within(0.01f));
        }

        [Test]
        public void BoxCast_TowardPillar_HitsAtExpectedFraction()
        {
            // Box half-extent 0.25 at (0,1,0): leading face x = 0.25; pillar face at x = 3.5 -> travel 3.25 of 10.
            var found = JoltQueries.BoxCast(system, new Vector3(0f, 1f, 0f), Vector3.One * 0.25f, Quaternion.Identity, Vector3.UnitX, 10f, out var hit);

            Assert.That(found, Is.True);
            Assert.That(hit.BodyID.ID, Is.EqualTo(pillarId.ID));
            Assert.That(hit.Fraction, Is.EqualTo(0.325f).Within(0.01f));
        }

        [Test]
        public void BoxCast_RotatedFortyFiveAboutZ_ContactPointDiscriminatesTiltSign()
        {
            // Discriminating orientation regression (review blocker B-1): a box elongated along its
            // local X (half-extents 0.5, 0.1, 0.1), rotated +45 degrees about Z, swept along +X
            // toward the pillar. The correct (alpha) orientation tilts the leading edge UP (+Y), so
            // the contact point sits ABOVE the box centre (y ~ 1.283 vs centre y = 1.0). An inverted
            // rotation (the transpose System.Numerics.CreateFromQuaternion produces) tilts the edge
            // DOWN, giving contact y ~ 0.717. The cast FRACTION is identical for both (the box's
            // X-extent is symmetric under the tilt, 0.3076 either way), so the fraction alone does
            // NOT discriminate; the contact-point Y sign does. This test fails if the rotation is
            // inverted.
            var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(Math.PI / 4));
            var found = JoltQueries.BoxCast(
                system, new Vector3(0f, 1.0f, 0f), new Vector3(0.5f, 0.1f, 0.1f),
                rotation, Vector3.UnitX, 10f, out var hit);

            Assert.That(found, Is.True);
            Assert.That(hit.BodyID.ID, Is.EqualTo(pillarId.ID));
            Assert.That(hit.Fraction, Is.EqualTo(0.3076f).Within(0.005f));
            Assert.That(hit.Point.X, Is.EqualTo(3.5f).Within(0.02f));
            Assert.That(hit.Point.Y, Is.EqualTo(1.283f).Within(0.02f));
            Assert.That(hit.Point.Z, Is.EqualTo(0f).Within(0.02f));
            // Explicit sign discrimination: the intended +Y tilt puts the contact above the centre.
            Assert.That(hit.Point.Y, Is.GreaterThan(1.0f),
                $"contact y={hit.Point.Y} must be above the box centre (y=1.0) for the +Y tilt; an inverted rotation gives ~0.717");
        }

        [Test]
        public void CapsuleCast_AlongX_HitsPillarAtExpectedFraction()
        {
            // Capsule axis (0,1,0)->(2,1,0) (along X), radius 0.25: leading cap tip at x = 2.25;
            // pillar face at x = 3.5 -> travel 1.25 of 10. The capsule's long axis must follow the
            // segment; a Z-aligned sweep would travel 2.25 instead.
            var found = JoltQueries.CapsuleCast(system, new Vector3(0f, 1f, 0f), new Vector3(2f, 1f, 0f), 0.25f, Vector3.UnitX, 10f, out var hit);

            Assert.That(found, Is.True);
            Assert.That(hit.BodyID.ID, Is.EqualTo(pillarId.ID));
            Assert.That(hit.Fraction, Is.EqualTo(0.125f).Within(0.01f));
            Assert.That(hit.Point.X, Is.EqualTo(3.5f).Within(0.05f));
        }

        [Test]
        public void CapsuleCast_AlongZ_HitsPillarAtExpectedFraction()
        {
            // Discriminating orientation regression: capsule axis (1,1,0)->(1,1,2) (along Z),
            // radius 0.25: the capsule spans z -0.25..2.25 and x 0.75..1.25, so the leading edge
            // is at x = 1.25 -> travel 2.25 of 10 -> fraction 0.225. A transposed (wrong-axis)
            // rotation would lay the capsule along X and travel 1.25 (fraction 0.125) instead.
            var found = JoltQueries.CapsuleCast(system, new Vector3(1f, 1f, 0f), new Vector3(1f, 1f, 2f), 0.25f, Vector3.UnitX, 10f, out var hit);

            Assert.That(found, Is.True);
            Assert.That(hit.BodyID.ID, Is.EqualTo(pillarId.ID));
            Assert.That(hit.Fraction, Is.EqualTo(0.225f).Within(0.01f));
            Assert.That(hit.Point.X, Is.EqualTo(3.5f).Within(0.05f));
        }

        [Test]
        public void OverlapPoint_InsidePillar_FindsIt_AndOutsideFindsNone()
        {
            var inside = new List<BodyID>();
            var insideCount = JoltQueries.OverlapPoint(system, new Vector3(4f, 1f, 0f), inside);

            Assert.That(insideCount, Is.EqualTo(1));
            Assert.That(inside[0].ID, Is.EqualTo(pillarId.ID));

            var outside = new List<BodyID>();
            var outsideCount = JoltQueries.OverlapPoint(system, new Vector3(0f, 5f, 0f), outside);

            Assert.That(outsideCount, Is.EqualTo(0));
            Assert.That(outside, Is.Empty);
        }

        [Test]
        public void OverlapSphere_AroundPillar_ReportsPenetrationAndNormal()
        {
            var hits = new List<JoltHit>();

            var count = JoltQueries.OverlapSphere(system, new Vector3(3.6f, 1f, 0f), 0.5f, hits);

            Assert.That(count, Is.EqualTo(1));
            Assert.That(hits[0].BodyID.ID, Is.EqualTo(pillarId.ID));
            Assert.That(hits[0].PenetrationDepth, Is.GreaterThan(0f));
            Assert.That(hits[0].Normal.LengthSquared(), Is.GreaterThan(0f));

            var empty = new List<JoltHit>();
            var emptyCount = JoltQueries.OverlapSphere(system, new Vector3(0f, 5f, 0f), 0.5f, empty);

            Assert.That(emptyCount, Is.EqualTo(0));
        }

        [Test]
        public void ShapeDef_BuildsEveryKindAndCreatesNativeShapes()
        {
            var expectedSettings = new Dictionary<JoltShapeKind, Type>
            {
                { JoltShapeKind.Box, typeof(BoxShapeSettings) },
                { JoltShapeKind.Sphere, typeof(SphereShapeSettings) },
                { JoltShapeKind.Capsule, typeof(CapsuleShapeSettings) },
                { JoltShapeKind.Cylinder, typeof(CylinderShapeSettings) },
                { JoltShapeKind.TaperedCapsule, typeof(TaperedCapsuleShapeSettings) },
                { JoltShapeKind.TaperedCylinder, typeof(TaperedCylinderShapeSettings) },
                { JoltShapeKind.Plane, typeof(PlaneShapeSettings) },
                { JoltShapeKind.ConvexHull, typeof(ConvexHullShapeSettings) },
                { JoltShapeKind.TriangleMesh, typeof(MeshShapeSettings) },
            };

            var hull = new Vector3[]
            {
                new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f),
                new Vector3(-0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f),
                new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f),
                new Vector3(-0.5f, 0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f),
            };

            var meshVertices = new Vector3[]
            {
                new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f),
                new Vector3(0.5f, 1f, 0f), new Vector3(0.5f, 0.5f, 1f),
            };
            var meshTriangles = new IndexedTriangle[]
            {
                new IndexedTriangle(0u, 1u, 2u), new IndexedTriangle(0u, 2u, 3u),
                new IndexedTriangle(0u, 3u, 1u), new IndexedTriangle(1u, 3u, 2u),
            };

            foreach (var kind in expectedSettings.Keys)
            {
                var def = new JoltShapeDef
                {
                    kind = kind,
                    radius = 1f,
                    halfHeight = 1f,
                    topRadius = 0.5f,
                    bottomRadius = 0.25f,
                    planeNormal = new Vector3(0f, 2f, 0f),
                    hullPoints = hull,
                    meshVertices = meshVertices,
                    meshTriangles = meshTriangles,
                };

                var settings = def.Build(Vector3.One);
                try
                {
                    Assert.That(settings, Is.InstanceOf(expectedSettings[kind]));

                    var shape = settings.Create();
                    Assert.That(shape, Is.Not.Null, $"kind {kind} produced no shape");
                    shapes.Add(shape);
                }
                finally
                {
                    settings.Dispose();
                }
            }
        }

        [Test]
        public void ShapeDef_BuildAppliesScaleToBoxDimensions()
        {
            var def = new JoltShapeDef { kind = JoltShapeKind.Box };
            var settings = def.Build(new Vector3(2f, 2f, 2f));
            Shape shape = null;
            try
            {
                shape = settings.Create();
                Assert.That(shape, Is.Not.Null);
                shapes.Add(shape);
            }
            finally
            {
                settings.Dispose();
            }

            var creation = new BodyCreationSettings(shape, new Vector3(20f, 0f, 0f), Quaternion.Identity, MotionType.Static, new ObjectLayer(0));
            var bodyId = system.BodyInterface.CreateAndAddBody(creation, Activation.Activate);
            creation.Dispose();
            system.Update(1f / 60f, 1, tempAllocator, jobs);

            // Scaled box: half-extents (1,1,1) at (20,0,0) -> top at y = 1. Ray from (20,1.5,0) down, max 3 -> travel 0.5.
            var found = JoltQueries.Raycast(system, new Vector3(20f, 1.5f, 0f), Vector3.UnitY * -1f, 3f, out var hit);

            Assert.That(found, Is.True);
            Assert.That(hit.BodyID.ID, Is.EqualTo(bodyId.ID));
            Assert.That(hit.Fraction, Is.EqualTo(0.5f / 3f).Within(0.01f));
            Assert.That(hit.Point.Y, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void ShapeDef_MissingHullOrMeshData_FallsBackToCube()
        {
            var hullDef = new JoltShapeDef { kind = JoltShapeKind.ConvexHull };
            var hullSettings = hullDef.Build(Vector3.One);
            Shape hullShape = null;
            try
            {
                hullShape = hullSettings.Create();
                Assert.That(hullShape, Is.Not.Null);
                shapes.Add(hullShape);
            }
            finally
            {
                hullSettings.Dispose();
            }
            Assert.That(hullSettings, Is.InstanceOf<BoxShapeSettings>());

            var meshDef = new JoltShapeDef { kind = JoltShapeKind.TriangleMesh };
            var meshSettings = meshDef.Build(Vector3.One);
            Shape meshShape = null;
            try
            {
                meshShape = meshSettings.Create();
                Assert.That(meshShape, Is.Not.Null);
                shapes.Add(meshShape);
            }
            finally
            {
                meshSettings.Dispose();
            }
            Assert.That(meshSettings, Is.InstanceOf<BoxShapeSettings>());
        }

        private BodyID AddBox(Vector3 halfExtents, Vector3 position)
        {
            var settings = new BoxShapeSettings(halfExtents);
            var shape = settings.Create();
            settings.Dispose();
            shapes.Add(shape);

            var creation = new BodyCreationSettings(shape, position, Quaternion.Identity, MotionType.Static, new ObjectLayer(0));
            var id = system.BodyInterface.CreateAndAddBody(creation, Activation.Activate);
            creation.Dispose();
            return id;
        }

        private BodyID AddSphere(float radius, Vector3 position)
        {
            var settings = new SphereShapeSettings(radius);
            var shape = settings.Create();
            settings.Dispose();
            shapes.Add(shape);

            var creation = new BodyCreationSettings(shape, position, Quaternion.Identity, MotionType.Static, new ObjectLayer(0));
            var id = system.BodyInterface.CreateAndAddBody(creation, Activation.Activate);
            creation.Dispose();
            return id;
        }
    }
}