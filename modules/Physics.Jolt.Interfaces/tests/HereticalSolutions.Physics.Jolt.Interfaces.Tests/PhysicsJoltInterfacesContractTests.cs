using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Numerics;

using HereticalSolutions.Physics.Jolt;

using NUnit.Framework;

namespace HereticalSolutions.Physics.Jolt.Interfaces.Tests
{
	/// <summary>
	/// Pure-contract tests for the Jolt physics contracts package. The package
	/// carries no implementation, so the surface is pinned by reflection and by
	/// the behavior of the layer configuration value model.
	/// </summary>
	[TestFixture]
	public class PhysicsJoltInterfacesContractTests
	{
		private static readonly Type[] ExpectedInterfaces =
		{
			typeof(IJoltCollisionShape),
			typeof(IJoltPhysicsEngine),
			typeof(IJoltRigidBody),
		};

		private static readonly Type[] ExpectedEnums =
		{
			typeof(JoltActivationMode),
			typeof(JoltMotionQuality),
			typeof(JoltMotionType),
			typeof(JoltShapeType),
		};

		[Test]
		public void ContractSurface_ExposesExactlyTheNinePublicTypesInOneNamespace()
		{
			Type[] exported = typeof(IJoltPhysicsEngine).Assembly.GetExportedTypes();

			Assert.AreEqual(9, exported.Length, "The contracts package must expose exactly nine public types.");
			Assert.IsTrue(
				exported.All(type => type.Namespace == "HereticalSolutions.Physics.Jolt"),
				"Every public type must live in the namespace HereticalSolutions.Physics.Jolt.");

			foreach (Type expected in ExpectedInterfaces)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsInterface, $"{expected.Name} must be an interface.");
			}

			foreach (Type expected in ExpectedEnums)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsEnum, $"{expected.Name} must be an enum.");
			}

			Type entry = exported.Single(type => type == typeof(JoltLayerEntry));
			Assert.IsTrue(entry.IsValueType && !entry.IsEnum, "JoltLayerEntry must be a value type (struct).");

			Type configuration = exported.Single(type => type == typeof(JoltLayerConfiguration));
			Assert.IsTrue(configuration.IsClass, "JoltLayerConfiguration must be a class.");
		}

		[Test]
		public void Package_ReferencesOnlyTheLoggingContractsFirstPartyAssembly()
		{
			AssemblyName[] referenced = typeof(IJoltPhysicsEngine).Assembly.GetReferencedAssemblies();

			AssemblyName[] firstParty = referenced
				.Where(name => name.Name.StartsWith("HereticalSolutions", StringComparison.Ordinal))
				.ToArray();
			Assert.AreEqual(1, firstParty.Length, "Exactly one first-party assembly may be referenced.");
			Assert.AreEqual(
				"HereticalSolutions.Logging.Interfaces",
				firstParty[0].Name,
				"The only first-party reference must be the logging contracts.");

			Assert.IsFalse(
				referenced.Any(name => name.Name.IndexOf("Jolt", StringComparison.OrdinalIgnoreCase) >= 0),
				"No JoltPhysicsSharp or Jolt interop assembly may be referenced.");
			Assert.IsFalse(
				referenced.Any(name => name.Name.IndexOf("Unity", StringComparison.OrdinalIgnoreCase) >= 0),
				"No Unity assembly may be referenced.");
		}

		[Test]
		public void JoltMotionType_PreservesSourceNumericValues()
		{
			Assert.AreEqual(0, (int)JoltMotionType.Static);
			Assert.AreEqual(1, (int)JoltMotionType.Kinematic);
			Assert.AreEqual(2, (int)JoltMotionType.Dynamic);

			CollectionAssert.AreEqual(
				new[] { "Static", "Kinematic", "Dynamic" },
				Enum.GetNames(typeof(JoltMotionType)));
		}

		[Test]
		public void JoltActivationMode_PreservesSourceNumericValues()
		{
			Assert.AreEqual(0, (int)JoltActivationMode.Activate);
			Assert.AreEqual(1, (int)JoltActivationMode.DontActivate);

			CollectionAssert.AreEqual(
				new[] { "Activate", "DontActivate" },
				Enum.GetNames(typeof(JoltActivationMode)));
		}

		[Test]
		public void JoltMotionQuality_PreservesSourceNumericValues()
		{
			Assert.AreEqual(0, (int)JoltMotionQuality.Discrete);
			Assert.AreEqual(1, (int)JoltMotionQuality.LinearCast);

			CollectionAssert.AreEqual(
				new[] { "Discrete", "LinearCast" },
				Enum.GetNames(typeof(JoltMotionQuality)));
		}

		[Test]
		public void JoltShapeType_PreservesDeclarationOrderAndValues()
		{
			CollectionAssert.AreEqual(
				new[] { "Box", "Sphere", "Capsule", "Cylinder", "Mesh", "ConvexHull", "Plane", "Compound" },
				Enum.GetNames(typeof(JoltShapeType)));

			string[] names = Enum.GetNames(typeof(JoltShapeType));
			for (int index = 0; index < names.Length; index++)
			{
				Assert.AreEqual(index, (int)Enum.Parse(typeof(JoltShapeType), names[index]));
			}
		}

		[Test]
		public void EngineContract_PreservesMemberSignaturesAndDefaults()
		{
			Type engine = typeof(IJoltPhysicsEngine);
			Assert.AreEqual(2, engine.GetProperties().Length, "IJoltPhysicsEngine must expose exactly two properties.");
			Assert.AreEqual(5, DeclaredMethods(engine).Length, "IJoltPhysicsEngine must expose exactly five methods.");

			PropertyInfo initialized = engine.GetProperty("IsInitialized");
			Assert.IsNotNull(initialized);
			Assert.AreEqual(typeof(bool), initialized.PropertyType);
			Assert.IsNull(initialized.SetMethod);

			PropertyInfo running = engine.GetProperty("IsRunning");
			Assert.IsNotNull(running);
			Assert.AreEqual(typeof(bool), running.PropertyType);
			Assert.IsNull(running.SetMethod);

			MethodInfo initialize = engine.GetMethod("Initialize");
			Assert.IsNotNull(initialize);
			Assert.AreEqual(typeof(void), initialize.ReturnType);
			Assert.AreEqual(1, initialize.GetParameters().Length);
			ParameterInfo logger = initialize.GetParameters()[0];
			Assert.AreEqual(typeof(HereticalSolutions.Logging.ILogger), logger.ParameterType);
			Assert.IsTrue(logger.HasDefaultValue);
			Assert.IsNull(logger.RawDefaultValue);

			MethodInfo shutdown = engine.GetMethod("Shutdown");
			Assert.IsNotNull(shutdown);
			Assert.AreEqual(0, shutdown.GetParameters().Length);

			MethodInfo update = engine.GetMethod("Update");
			Assert.IsNotNull(update);
			Assert.AreEqual(typeof(void), update.ReturnType);
			ParameterInfo[] updateParameters = update.GetParameters();
			Assert.AreEqual(2, updateParameters.Length);
			Assert.AreEqual(typeof(float), updateParameters[0].ParameterType);
			Assert.IsFalse(updateParameters[0].HasDefaultValue);
			Assert.AreEqual(typeof(int), updateParameters[1].ParameterType);
			Assert.IsTrue(updateParameters[1].HasDefaultValue);
			Assert.AreEqual(1, updateParameters[1].RawDefaultValue);

			MethodInfo setGravity = engine.GetMethod("SetGravity");
			Assert.IsNotNull(setGravity);
			Assert.AreEqual(typeof(void), setGravity.ReturnType);
			Assert.AreEqual(typeof(Vector3), setGravity.GetParameters()[0].ParameterType);

			MethodInfo getGravity = engine.GetMethod("GetGravity");
			Assert.IsNotNull(getGravity);
			Assert.AreEqual(typeof(Vector3), getGravity.ReturnType);
			Assert.AreEqual(0, getGravity.GetParameters().Length);
		}

		[Test]
		public void CollisionShapeContract_PreservesMemberSignatures()
		{
			Type shape = typeof(IJoltCollisionShape);
			Assert.AreEqual(1, shape.GetProperties().Length, "IJoltCollisionShape must expose exactly one property.");
			Assert.AreEqual(2, DeclaredMethods(shape).Length, "IJoltCollisionShape must expose exactly two methods.");

			PropertyInfo shapeType = shape.GetProperty("ShapeType");
			Assert.IsNotNull(shapeType);
			Assert.AreEqual(typeof(JoltShapeType), shapeType.PropertyType);
			Assert.IsNull(shapeType.SetMethod);

			MethodInfo underlying = shape.GetMethod("GetUnderlyingShape");
			Assert.IsNotNull(underlying);
			Assert.AreEqual(typeof(object), underlying.ReturnType);
			Assert.AreEqual(0, underlying.GetParameters().Length);

			MethodInfo dispose = shape.GetMethod("Dispose");
			Assert.IsNotNull(dispose);
			Assert.AreEqual(typeof(void), dispose.ReturnType);
			Assert.AreEqual(0, dispose.GetParameters().Length);
		}

		[Test]
		public void RigidBodyContract_PreservesMemberSurface()
		{
			Type body = typeof(IJoltRigidBody);
			Assert.AreEqual(4, body.GetProperties().Length, "IJoltRigidBody must expose exactly four properties.");
			Assert.AreEqual(19, DeclaredMethods(body).Length, "IJoltRigidBody must expose exactly nineteen methods.");

			PropertyInfo bodyId = body.GetProperty("BodyID");
			Assert.IsNotNull(bodyId);
			Assert.AreEqual(typeof(uint), bodyId.PropertyType);
			Assert.IsNull(bodyId.SetMethod);

			PropertyInfo inWorld = body.GetProperty("IsInWorld");
			Assert.IsNotNull(inWorld);
			Assert.AreEqual(typeof(bool), inWorld.PropertyType);

			PropertyInfo motionType = body.GetProperty("MotionType");
			Assert.IsNotNull(motionType);
			Assert.AreEqual(typeof(JoltMotionType), motionType.PropertyType);
			Assert.IsNotNull(motionType.SetMethod);

			PropertyInfo active = body.GetProperty("IsActive");
			Assert.IsNotNull(active);
			Assert.AreEqual(typeof(bool), active.PropertyType);
			Assert.IsNull(active.SetMethod);

			MethodInfo create = body.GetMethod("Create");
			Assert.IsNotNull(create);
			Assert.AreEqual(typeof(void), create.ReturnType);
			ParameterInfo[] createParameters = create.GetParameters();
			Assert.AreEqual(12, createParameters.Length);
			Assert.AreEqual(typeof(IJoltPhysicsEngine), createParameters[0].ParameterType);
			Assert.AreEqual(typeof(IJoltCollisionShape), createParameters[1].ParameterType);
			Assert.AreEqual(typeof(Vector3), createParameters[2].ParameterType);
			Assert.AreEqual(typeof(Quaternion), createParameters[3].ParameterType);
			Assert.AreEqual(typeof(JoltMotionType), createParameters[4].ParameterType);
			Assert.AreEqual(typeof(uint), createParameters[5].ParameterType);
			AssertDefault(createParameters[6], typeof(float), 0.3f);
			AssertDefault(createParameters[7], typeof(float), 0.0f);
			AssertDefault(createParameters[8], typeof(float), 0.05f);
			AssertDefault(createParameters[9], typeof(float), 0.05f);
			AssertDefault(createParameters[10], typeof(float), 1.0f);
			AssertDefault(createParameters[11], typeof(bool), false);

			MethodInfo addToWorld = body.GetMethod("AddToWorld");
			Assert.IsNotNull(addToWorld);
			Assert.AreEqual(1, addToWorld.GetParameters().Length);
			AssertDefault(addToWorld.GetParameters()[0], typeof(JoltActivationMode), (int)JoltActivationMode.Activate);

			AssertNoArgVoid(body, "RemoveFromWorld");
			AssertNoArgVoid(body, "Destroy");
			AssertNoArgVoid(body, "Activate");
			AssertNoArgVoid(body, "Deactivate");

			AssertVectorAccessor(body, "GetPosition");
			AssertQuaternionAccessor(body, "GetRotation");
			AssertVectorAccessor(body, "GetLinearVelocity");
			AssertVectorAccessor(body, "GetAngularVelocity");

			AssertVectorSetter(body, "SetPosition");
			AssertQuaternionSetter(body, "SetRotation");
			AssertVectorSetter(body, "SetLinearVelocity");
			AssertVectorSetter(body, "SetAngularVelocity");

			MethodInfo setBoth = body.GetMethod("SetPositionAndRotation");
			Assert.IsNotNull(setBoth);
			Assert.AreEqual(typeof(void), setBoth.ReturnType);
			Assert.AreEqual(typeof(Vector3), setBoth.GetParameters()[0].ParameterType);
			Assert.AreEqual(typeof(Quaternion), setBoth.GetParameters()[1].ParameterType);

			AssertVectorConsumer(body, "AddForce");
			AssertVectorConsumer(body, "AddImpulse");
			AssertVectorConsumer(body, "AddTorque");

			MethodInfo setLayer = body.GetMethod("SetObjectLayer");
			Assert.IsNotNull(setLayer);
			Assert.AreEqual(typeof(void), setLayer.ReturnType);
			Assert.AreEqual(typeof(uint), setLayer.GetParameters()[0].ParameterType);
		}

		[Test]
		public void LayerConfiguration_DefaultShapeAndSerializableAttributes()
		{
			JoltLayerConfiguration configuration = new JoltLayerConfiguration();
			Assert.IsNotNull(configuration.Layers);
			Assert.AreEqual(0, configuration.Layers.Count);
			Assert.IsNotNull(configuration.CollisionMatrix);
			Assert.AreEqual(0, configuration.CollisionMatrix.Count);
			Assert.AreEqual(0, configuration.LayerCount);

			Assert.IsTrue(
				typeof(JoltLayerConfiguration).IsDefined(typeof(SerializableAttribute), false),
				"JoltLayerConfiguration must carry [Serializable].");
			Assert.IsTrue(
				typeof(JoltLayerEntry).IsDefined(typeof(SerializableAttribute), false),
				"JoltLayerEntry must carry [Serializable].");

			FieldInfo[] entryFields = typeof(JoltLayerEntry).GetFields(BindingFlags.Public | BindingFlags.Instance);
			Assert.AreEqual(3, entryFields.Length);
			Assert.AreEqual(typeof(string), SingleField(entryFields, "Name").FieldType);
			Assert.AreEqual(typeof(uint), SingleField(entryFields, "ObjectLayerIndex").FieldType);
			Assert.AreEqual(typeof(byte), SingleField(entryFields, "BroadPhaseLayerIndex").FieldType);

			FieldInfo[] configurationFields = typeof(JoltLayerConfiguration).GetFields(BindingFlags.Public | BindingFlags.Instance);
			Assert.AreEqual(2, configurationFields.Length);
			Assert.AreEqual(typeof(List<JoltLayerEntry>), SingleField(configurationFields, "Layers").FieldType);
			Assert.AreEqual(typeof(Dictionary<uint, uint>), SingleField(configurationFields, "CollisionMatrix").FieldType);
		}

		[Test]
		public void LayerConfiguration_CollisionMatrixBehaviorIsPinned()
		{
			JoltLayerConfiguration configuration = new JoltLayerConfiguration();
			configuration.Layers.Add(new JoltLayerEntry { Name = "Default", ObjectLayerIndex = 0, BroadPhaseLayerIndex = 0 });
			configuration.Layers.Add(new JoltLayerEntry { Name = "Player", ObjectLayerIndex = 1, BroadPhaseLayerIndex = 1 });
			configuration.CollisionMatrix[0] = 1u << 1;

			Assert.AreEqual(2, configuration.LayerCount);

			Assert.IsTrue(configuration.CanLayersCollide(0, 1), "Bit 1 of layer 0's mask must collide.");
			Assert.IsFalse(configuration.CanLayersCollide(0, 0), "Bit 0 of layer 0's mask must not collide.");
			Assert.IsFalse(configuration.CanLayersCollide(1, 0), "Layer 1 has no matrix entry.");
			Assert.IsFalse(configuration.CanLayersCollide(2, 0), "Layer index beyond LayerCount must not collide.");
			Assert.IsFalse(configuration.CanLayersCollide(0, 2), "Target layer index beyond LayerCount must not collide.");

			JoltLayerConfiguration empty = new JoltLayerConfiguration();
			Assert.IsFalse(empty.CanLayersCollide(0, 0), "An empty configuration must not collide.");
		}

		[Test]
		public void LayerConfiguration_LookupsPreserveSourceSemantics()
		{
			JoltLayerConfiguration configuration = new JoltLayerConfiguration();
			configuration.Layers.Add(new JoltLayerEntry { Name = "Default", ObjectLayerIndex = 0, BroadPhaseLayerIndex = 3 });
			configuration.Layers.Add(new JoltLayerEntry { Name = "Player", ObjectLayerIndex = 7, BroadPhaseLayerIndex = 4 });

			Assert.AreEqual(7u, configuration.GetObjectLayerByName("Player"));
			Assert.AreEqual(0u, configuration.GetObjectLayerByName("Default"));
			Assert.IsNull(configuration.GetObjectLayerByName("Missing"));

			Assert.AreEqual((byte)4, configuration.GetBroadPhaseLayerByObjectLayer(7));
			Assert.AreEqual((byte)3, configuration.GetBroadPhaseLayerByObjectLayer(0));
			Assert.IsNull(configuration.GetBroadPhaseLayerByObjectLayer(99));

			JoltLayerConfiguration empty = new JoltLayerConfiguration();
			Assert.IsNull(empty.GetObjectLayerByName("Default"));
			Assert.IsNull(empty.GetBroadPhaseLayerByObjectLayer(0));
		}

		private static MethodInfo[] DeclaredMethods(Type type)
		{
			return type.GetMethods().Where(method => !method.IsSpecialName).ToArray();
		}

		private static void AssertDefault(ParameterInfo parameter, Type type, object expected)
		{
			Assert.AreEqual(type, parameter.ParameterType);
			Assert.IsTrue(parameter.HasDefaultValue, $"{parameter.Name} must declare a default.");
			Assert.AreEqual(expected, parameter.RawDefaultValue);
		}

		private static void AssertNoArgVoid(Type body, string name)
		{
			MethodInfo method = body.GetMethod(name);
			Assert.IsNotNull(method, $"{name} must exist.");
			Assert.AreEqual(typeof(void), method.ReturnType);
			Assert.AreEqual(0, method.GetParameters().Length);
		}

		private static void AssertVectorAccessor(Type body, string name)
		{
			MethodInfo method = body.GetMethod(name);
			Assert.IsNotNull(method, $"{name} must exist.");
			Assert.AreEqual(typeof(Vector3), method.ReturnType);
			Assert.AreEqual(0, method.GetParameters().Length);
		}

		private static void AssertQuaternionAccessor(Type body, string name)
		{
			MethodInfo method = body.GetMethod(name);
			Assert.IsNotNull(method, $"{name} must exist.");
			Assert.AreEqual(typeof(Quaternion), method.ReturnType);
			Assert.AreEqual(0, method.GetParameters().Length);
		}

		private static void AssertVectorSetter(Type body, string name)
		{
			MethodInfo method = body.GetMethod(name);
			Assert.IsNotNull(method, $"{name} must exist.");
			Assert.AreEqual(typeof(void), method.ReturnType);
			Assert.AreEqual(1, method.GetParameters().Length);
			Assert.AreEqual(typeof(Vector3), method.GetParameters()[0].ParameterType);
		}

		private static void AssertQuaternionSetter(Type body, string name)
		{
			MethodInfo method = body.GetMethod(name);
			Assert.IsNotNull(method, $"{name} must exist.");
			Assert.AreEqual(typeof(void), method.ReturnType);
			Assert.AreEqual(1, method.GetParameters().Length);
			Assert.AreEqual(typeof(Quaternion), method.GetParameters()[0].ParameterType);
		}

		private static void AssertVectorConsumer(Type body, string name)
		{
			MethodInfo method = body.GetMethod(name);
			Assert.IsNotNull(method, $"{name} must exist.");
			Assert.AreEqual(typeof(void), method.ReturnType);
			Assert.AreEqual(1, method.GetParameters().Length);
			Assert.AreEqual(typeof(Vector3), method.GetParameters()[0].ParameterType);
		}

		private static FieldInfo SingleField(FieldInfo[] fields, string name)
		{
			return fields.Single(field => field.Name == name);
		}
	}
}