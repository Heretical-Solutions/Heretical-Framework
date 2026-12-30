using System;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using HereticalSolutions.Physics.Jolt;
using JoltPhysicsSharp;
using NUnit.Framework;

namespace HereticalSolutions.Physics.Jolt.Primitives.Tests
{
    [TestFixture]
    public class JoltPhysicsEngineGuardTests
    {
        [Test]
        public void NewEngine_ExposesInactiveStateWithoutNativeSystem()
        {
            var engine = new JoltPhysicsEngine();

            Assert.That(engine.IsInitialized, Is.False);
            Assert.That(engine.IsRunning, Is.False);
            Assert.That(engine.AutoStep, Is.True);
            Assert.That(engine.NativeSystem, Is.Null);
            Assert.That(engine.BodyInterface.IsNull, Is.True);
            Assert.That(engine.BodyInterfaceNoLock.IsNull, Is.True);
            Assert.That(engine.BodyLockInterface.HasValue, Is.False);
            Assert.That(engine.LayerConfiguration, Is.Null);
        }

        [Test]
        public void StartSimulation_BeforeInitialize_StaysStopped()
        {
            var engine = new JoltPhysicsEngine();

            engine.StartSimulation();

            Assert.That(engine.IsRunning, Is.False);
            Assert.That(engine.IsInitialized, Is.False);
            Assert.That(engine.NativeSystem, Is.Null);
        }

        [Test]
        public void UpdateAndManualStep_BeforeStart_AreNoOps()
        {
            var engine = new JoltPhysicsEngine();

            Assert.DoesNotThrow(() => engine.Update(0.016f));
            Assert.DoesNotThrow(() => engine.ManualStep(0.016f));
            Assert.That(engine.IsRunning, Is.False);
        }

        [Test]
        public void GravityAccessors_BeforeInitialize_UseSafeDefaults()
        {
            var engine = new JoltPhysicsEngine();

            Assert.That(engine.GetGravity(), Is.EqualTo(new Vector3(0f, -9.81f, 0f)));

            engine.SetGravity(new Vector3(0f, -1f, 0f));

            Assert.That(engine.GetGravity(), Is.EqualTo(new Vector3(0f, -9.81f, 0f)));
        }

        [Test]
        public void Shutdown_BeforeInitialize_IsSafeAndKeepsInactiveState()
        {
            var engine = new JoltPhysicsEngine();

            Assert.DoesNotThrow(() => engine.Shutdown());

            Assert.That(engine.IsInitialized, Is.False);
            Assert.That(engine.IsRunning, Is.False);
            Assert.That(engine.NativeSystem, Is.Null);
        }
    }

    [TestFixture]
    public class JoltPrimitivesContractSurfaceTests
    {
        [Test]
        public void Assembly_ExposesExactlyTheExpectedPublicTypesInOneNamespace()
        {
            var expected = new[]
            {
                "JoltPhysicsEngine",
                "JoltBoxShape",
                "JoltCapsuleShape",
                "JoltCompoundShape",
                "JoltContactEvent",
                "JoltContactEventKind",
                "JoltCylinderShape",
                "JoltMeshShape",
                "JoltPhysicsExtensions",
                "JoltRigidBody",
                "JoltSphereShape",
                "JoltRaycastHit",
            };

            var exported = typeof(JoltPhysicsEngine).Assembly.GetExportedTypes();

            Assert.That(exported.Select(type => type.Name).OrderBy(name => name, StringComparer.Ordinal), Is.EqualTo(expected.OrderBy(name => name, StringComparer.Ordinal)));
            Assert.That(exported, Has.All.Property("Namespace").EqualTo("HereticalSolutions.Physics.Jolt"));
            Assert.That(exported.Select(type => type.Name), Has.None.Match("V[0-9]+$"));
        }

        [Test]
        public void Implementations_HonorTheLandedContracts()
        {
            Assert.That(typeof(IJoltPhysicsEngine).IsAssignableFrom(typeof(JoltPhysicsEngine)), Is.True);
            Assert.That(typeof(IJoltRigidBody).IsAssignableFrom(typeof(JoltRigidBody)), Is.True);
            Assert.That(typeof(JoltRigidBody).GetProperty("BodyID").PropertyType, Is.EqualTo(typeof(uint)));

            var shapes = new[]
            {
                typeof(JoltBoxShape),
                typeof(JoltSphereShape),
                typeof(JoltCapsuleShape),
                typeof(JoltCylinderShape),
                typeof(JoltMeshShape),
                typeof(JoltCompoundShape),
            };

            foreach (var shape in shapes)
            {
                Assert.That(typeof(IJoltCollisionShape).IsAssignableFrom(shape), Is.True);
                Assert.That(typeof(IJoltCollisionShape).GetMethod("Dispose"), Is.Not.Null);
                Assert.That(shape.GetMethod("Dispose"), Is.Not.Null);

                var shapeType = shape.GetProperty("ShapeType");
                Assert.That(shapeType, Is.Not.Null);
                Assert.That(shapeType.PropertyType, Is.EqualTo(typeof(JoltShapeType)));
                Assert.That(shape.GetMethod("GetUnderlyingShape").ReturnType, Is.EqualTo(typeof(object)));
            }
        }

        [Test]
        public void RaycastHit_CarriesTheSourceResultFields()
        {
            var type = typeof(JoltRaycastHit);
            Assert.That(type.IsValueType, Is.True);

            var expected = new (string Name, Type FieldType)[]
            {
                ("BodyID", typeof(uint)),
                ("Position", typeof(Vector3)),
                ("Fraction", typeof(float)),
                ("Hit", typeof(bool)),
            };

            foreach (var (name, fieldType) in expected)
            {
                var field = type.GetField(name);
                Assert.That(field, Is.Not.Null);
                Assert.That(field.FieldType, Is.EqualTo(fieldType));
            }
        }

        [Test]
        public void QueryExtensions_ExposeTheSourceSignatures()
        {
            var extensions = typeof(JoltPhysicsExtensions);
            Assert.That(extensions.IsAbstract && extensions.IsSealed, Is.True);

            AssertExtension(extensions.GetMethod("Raycast"), new[]
            {
                typeof(JoltPhysicsEngine), typeof(Vector3), typeof(Vector3), typeof(float), typeof(JoltRaycastHit),
            });
            AssertExtension(extensions.GetMethod("OverlapBox"), new[]
            {
                typeof(JoltPhysicsEngine), typeof(Vector3), typeof(Vector3), typeof(uint[]),
            });
            AssertExtension(extensions.GetMethod("OverlapSphere"), new[]
            {
                typeof(JoltPhysicsEngine), typeof(Vector3), typeof(float), typeof(uint[]),
            });
        }

        private static void AssertExtension(MethodInfo method, Type[] parameterTypes)
        {
            Assert.That(method, Is.Not.Null);
            Assert.That(method.IsStatic, Is.True);
            Assert.That(method.IsDefined(typeof(ExtensionAttribute), false), Is.True);

            var parameters = method.GetParameters();
            Assert.That(parameters.Length, Is.EqualTo(parameterTypes.Length));
            for (var i = 0; i < parameterTypes.Length; i++)
            {
                var parameterType = parameters[i].ParameterType;
                if (parameterType.IsByRef)
                    parameterType = parameterType.GetElementType();
                Assert.That(parameterType, Is.EqualTo(parameterTypes[i]));
                Assert.That(parameters[i].IsOut, Is.EqualTo(i == parameterTypes.Length - 1));
            }
        }

        [Test]
        public void DependencyClosure_ReferencesOnlyTheDeclaredPackages()
        {
            var references = typeof(JoltPhysicsEngine).Assembly
                .GetReferencedAssemblies()
                .Select(reference => reference.Name)
                .ToArray();

            var firstParty = references
                .Where(name => name.StartsWith("HereticalSolutions.", StringComparison.Ordinal))
                .ToArray();
            Assert.That(firstParty, Is.EquivalentTo(new[]
            {
                "HereticalSolutions.Physics.Jolt.Interfaces",
                "HereticalSolutions.Collections.Concurrent",
                "HereticalSolutions.Logging.Interfaces",
            }));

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

        [Test]
        public void MotionAndActivationEnums_AlignWithTheOfficialBinding()
        {
            Assert.That((int)JoltMotionType.Static, Is.EqualTo((int)MotionType.Static));
            Assert.That((int)JoltMotionType.Kinematic, Is.EqualTo((int)MotionType.Kinematic));
            Assert.That((int)JoltMotionType.Dynamic, Is.EqualTo((int)MotionType.Dynamic));
            Assert.That((int)JoltActivationMode.Activate, Is.EqualTo((int)Activation.Activate));
            Assert.That((int)JoltActivationMode.DontActivate, Is.EqualTo((int)Activation.DontActivate));
        }
    }
}