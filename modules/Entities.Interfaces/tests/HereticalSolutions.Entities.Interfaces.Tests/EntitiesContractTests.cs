using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;

using HereticalSolutions.Entities;

using NUnit.Framework;

namespace HereticalSolutions.Entities.Interfaces.Tests
{
	/// <summary>
	/// Pure-contract tests for the entities contracts package. The package
	/// carries no implementation, so the surface is pinned by reflection and by
	/// the behavior of the value types (enums and readonly structs).
	/// </summary>
	[TestFixture]
	public class EntitiesContractTests
	{
		private static readonly Type[] ExpectedInterfaces =
		{
			typeof(IEntityDescriptor),
			typeof(IEntityDescriptor<>),
			typeof(IReadOnlyEntityWithComponents),
			typeof(IEntityWithComponents),
			typeof(IDebuggableEntityDescriptor),
			typeof(IReadOnlyEntityWithOwnership),
			typeof(IEntityWithOwnership),
			typeof(IEntityWithPrototype),
			typeof(IReadOnlyReusableEntity),
			typeof(IReusableEntity),
			typeof(IReadOnlyEntityManager),
			typeof(IEntityManager),
			typeof(IEntityManagerWithPrototypes),
			typeof(IPrototypeRepository),
			typeof(IPrototypeRepository<>),
		};

		private static readonly Type[] ExpectedEnums =
		{
			typeof(EEntityOwnership),
			typeof(EEntityScope),
			typeof(ESpawnStage),
		};

		private static readonly Type[] ExpectedValueTypes =
		{
			typeof(EntityRef),
			typeof(PrototypeRef),
			typeof(SpawnError),
			typeof(TransformSeed),
			typeof(ViewBindingRequest),
		};

		[Test]
		public void ContractSurface_ExposesExactlyTheTwentySixPublicTypesInOneNamespace()
		{
			Type[] exported = typeof(EntityRef).Assembly.GetExportedTypes();

			Assert.AreEqual(26, exported.Length, "The contracts package must expose exactly twenty-six public types.");
			Assert.IsTrue(
				exported.All(type => type.Namespace == "HereticalSolutions.Entities"),
				"Every public type must live in the normalized namespace HereticalSolutions.Entities.");

			foreach (Type expected in ExpectedInterfaces)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsInterface, $"{expected.Name} must be an interface.");
				Assert.AreEqual(expected.IsGenericTypeDefinition, actual.IsGenericTypeDefinition, $"{expected.Name} genericity must match.");
			}

			foreach (Type expected in ExpectedEnums)
			{
				Type actual = exported.Single(type => type == expected);
				Assert.IsTrue(actual.IsEnum, $"{expected.Name} must be an enum.");
			}

			foreach (Type expected in ExpectedValueTypes)
			{
				Type actual = exported.Single(type => type == expected);
				Assert.IsTrue(actual.IsValueType, $"{expected.Name} must be a value type (readonly struct).");
				Assert.IsFalse(actual.IsEnum, $"{expected.Name} must not be an enum.");
			}

			Type componentOverride = exported.Single(type => type == typeof(ComponentOverride));
			Type spawnRequest = exported.Single(type => type == typeof(SpawnRequest));
			Assert.IsTrue(componentOverride.IsClass && !componentOverride.IsAbstract && !componentOverride.IsSealed, "ComponentOverride must be a plain class.");
			Assert.IsTrue(spawnRequest.IsClass && !spawnRequest.IsAbstract && !spawnRequest.IsSealed, "SpawnRequest must be a plain class.");

			Type stableStringHash = exported.Single(type => type == typeof(StableStringHash));
			Assert.IsTrue(stableStringHash.IsClass && stableStringHash.IsAbstract && stableStringHash.IsSealed, "StableStringHash must be a static class.");
		}

		[Test]
		public void EEntityOwnership_PreservesSourceNumericValues()
		{
			Assert.AreEqual(0, (int)EEntityOwnership.NONE);
			Assert.AreEqual(1, (int)EEntityOwnership.LOCAL);
			Assert.AreEqual(2, (int)EEntityOwnership.HOST);
			Assert.AreEqual(3, (int)EEntityOwnership.CLIENT);
			Assert.AreEqual(4, (int)EEntityOwnership.HOST_HEADLESS);

			CollectionAssert.AreEqual(
				new[] { "NONE", "LOCAL", "HOST", "CLIENT", "HOST_HEADLESS" },
				Enum.GetNames(typeof(EEntityOwnership)));
		}

		[Test]
		public void EEntityScope_PreservesSourceNumericValues()
		{
			Assert.AreEqual(0, (int)EEntityScope.REPLICATED);
			Assert.AreEqual(1, (int)EEntityScope.LOCAL_SIM);
			Assert.AreEqual(2, (int)EEntityScope.VISUAL_ONLY);

			CollectionAssert.AreEqual(
				new[] { "REPLICATED", "LOCAL_SIM", "VISUAL_ONLY" },
				Enum.GetNames(typeof(EEntityScope)));
		}

		[Test]
		public void ESpawnStage_PreservesSourceNumericValues()
		{
			Assert.AreEqual(0, (int)ESpawnStage.NONE);
			Assert.AreEqual(1, (int)ESpawnStage.VALIDATION);
			Assert.AreEqual(2, (int)ESpawnStage.REF_ALLOCATION);
			Assert.AreEqual(3, (int)ESpawnStage.NATIVE_CREATION);
			Assert.AreEqual(4, (int)ESpawnStage.PROTOTYPE_APPLICATION);
			Assert.AreEqual(5, (int)ESpawnStage.OVERRIDE_APPLICATION);
			Assert.AreEqual(6, (int)ESpawnStage.TRANSFORM_SEEDING);
			Assert.AreEqual(7, (int)ESpawnStage.VIEW_BINDING);
			Assert.AreEqual(8, (int)ESpawnStage.POST_SPAWN);
			Assert.AreEqual(9, (int)ESpawnStage.REGISTRATION);

			CollectionAssert.AreEqual(
				new[]
				{
					"NONE", "VALIDATION", "REF_ALLOCATION", "NATIVE_CREATION", "PROTOTYPE_APPLICATION",
					"OVERRIDE_APPLICATION", "TRANSFORM_SEEDING", "VIEW_BINDING", "POST_SPAWN", "REGISTRATION",
				},
				Enum.GetNames(typeof(ESpawnStage)));
		}

		[Test]
		public void EntityRef_PreservesIdentityAndEqualitySemantics()
		{
			EntityRef live = new EntityRef(7, 2);
			Assert.AreEqual(7L, live.Id);
			Assert.AreEqual(2, live.Generation);
			Assert.AreEqual(-1, live.WorldId);
			Assert.IsTrue(live.IsValid);
			Assert.IsTrue(new EntityRef(0, 0).IsValid);
			Assert.IsFalse(new EntityRef(-1, 0).IsValid);

			EntityRef none = EntityRef.None;
			Assert.AreEqual(-1L, none.Id);
			Assert.AreEqual(0, none.Generation);
			Assert.AreEqual(-1, none.WorldId);
			Assert.IsFalse(none.IsValid);

			Assert.IsTrue(live.Equals(new EntityRef(7, 2, -1)));
			Assert.IsTrue(live == new EntityRef(7, 2));
			Assert.IsFalse(live == new EntityRef(7, 3));
			Assert.IsFalse(live == new EntityRef(8, 2));
			Assert.IsFalse(live == new EntityRef(7, 2, 1));
			Assert.IsTrue(live != new EntityRef(7, 3));
			Assert.IsTrue(live.Equals((object)new EntityRef(7, 2)));
			Assert.IsFalse(live.Equals((object)"not a ref"));
			Assert.IsFalse(live.Equals(null));
			Assert.AreEqual(new EntityRef(7, 2).GetHashCode(), live.GetHashCode());
			Assert.DoesNotThrow(() => new EntityRef(long.MaxValue, int.MaxValue, int.MaxValue).GetHashCode());

			Assert.AreEqual("Entity(7:2@W-1)", live.ToString());
			Assert.AreEqual("Entity(1:0@W5)", new EntityRef(1, 0, 5).ToString());
			Assert.AreEqual("Entity(None)", none.ToString());
		}

		[Test]
		public void PrototypeRef_PreservesIdentityAndHashSemantics()
		{
			PrototypeRef hero = new PrototypeRef("hero");
			Assert.AreEqual("hero", hero.Id);
			Assert.AreEqual(StableStringHash.Compute("hero"), hero.Hash);
			Assert.IsTrue(hero.IsValid);

			PrototypeRef nullId = new PrototypeRef(null);
			Assert.IsNull(nullId.Id);
			Assert.AreEqual(0, nullId.Hash);
			Assert.IsFalse(nullId.IsValid);

			PrototypeRef none = PrototypeRef.None;
			Assert.IsNull(none.Id);
			Assert.AreEqual(0, none.Hash);
			Assert.IsFalse(none.IsValid);

			PrototypeRef fromHash = PrototypeRef.FromHash(42);
			Assert.IsNull(fromHash.Id);
			Assert.AreEqual(42, fromHash.Hash);
			Assert.IsTrue(fromHash.IsValid);
			Assert.IsFalse(PrototypeRef.FromHash(0).IsValid);

			Assert.IsTrue(hero.Equals(new PrototypeRef("hero")));
			Assert.IsTrue(hero == new PrototypeRef("hero"));
			Assert.IsFalse(hero == PrototypeRef.FromHash(hero.Hash));
			Assert.IsTrue(hero != PrototypeRef.FromHash(hero.Hash));
			Assert.IsTrue(hero.Equals((object)new PrototypeRef("hero")));
			Assert.IsFalse(hero.Equals((object)"not a ref"));
			Assert.AreEqual(hero.Hash, hero.GetHashCode());

			Assert.AreEqual("Prototype(hero)", hero.ToString());
			Assert.AreEqual("Prototype(None)", none.ToString());
		}

		[Test]
		public void StableStringHash_MatchesDeterministicFNV1a32()
		{
			Assert.AreEqual(unchecked((int)2166136261u), StableStringHash.Compute(""));
			Assert.AreEqual(unchecked((int)0xE40C292Cu), StableStringHash.Compute("a"));
			Assert.AreEqual(unchecked((int)0xBF9CF968u), StableStringHash.Compute("foobar"));
			Assert.AreEqual(StableStringHash.Compute("hero"), StableStringHash.Compute("hero"));
			Assert.AreNotEqual(StableStringHash.Compute("A"), StableStringHash.Compute("a"));
		}

		[Test]
		public void SpawnError_PreservesStageAndReason()
		{
			SpawnError error = new SpawnError(ESpawnStage.VALIDATION, "bad request");
			Assert.AreEqual(ESpawnStage.VALIDATION, error.FailedStage);
			Assert.AreEqual("bad request", error.Reason);
			Assert.AreEqual("VALIDATION: bad request", error.ToString());

			SpawnError none = SpawnError.None;
			Assert.AreEqual(ESpawnStage.NONE, none.FailedStage);
			Assert.IsNull(none.Reason);
			Assert.AreEqual("NONE: ", none.ToString());

			SpawnError defaulted = default;
			Assert.AreEqual(ESpawnStage.NONE, defaulted.FailedStage);
			Assert.IsNull(defaulted.Reason);
		}

		[Test]
		public void ComponentOverride_PreservesSurfaceAndGuards()
		{
			ComponentOverride componentOverride = new ComponentOverride(typeof(int), 5);
			Assert.AreSame(typeof(int), componentOverride.ComponentType);
			Assert.AreEqual(5, componentOverride.ComponentValue);

			ComponentOverride nullValue = new ComponentOverride(typeof(string), null);
			Assert.IsNull(nullValue.ComponentValue);

			ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
				() => new ComponentOverride(null, null));
			Assert.AreEqual("componentType", exception.ParamName);

			ComponentOverride created = ComponentOverride.Create<double>(1.5);
			Assert.AreSame(typeof(double), created.ComponentType);
			Assert.AreEqual(1.5, created.ComponentValue);

			PropertyInfo componentTypeProperty = typeof(ComponentOverride).GetProperty("ComponentType");
			Assert.IsNotNull(componentTypeProperty.SetMethod);
			Assert.IsFalse(componentTypeProperty.SetMethod.IsPublic);
			PropertyInfo componentValueProperty = typeof(ComponentOverride).GetProperty("ComponentValue");
			Assert.IsNotNull(componentValueProperty.SetMethod);
			Assert.IsFalse(componentValueProperty.SetMethod.IsPublic);
		}

		[Test]
		public void SpawnRequest_PreservesDefaultsAndFluentSurface()
		{
			SpawnRequest request = new SpawnRequest();
			AssertDefaults(request);

			ComponentOverride single = ComponentOverride.Create<int>(1);
			List<ComponentOverride> overrides = new List<ComponentOverride> { single };
			object dataSource = new object();
			TransformSeed seed = new TransformSeed(Vector3.One, Quaternion.Identity);
			ViewBindingRequest binding = new ViewBindingRequest("pool");

			SpawnRequest staged = request
				.WithPrototype(new PrototypeRef("hero"))
				.WithPreAllocatedRef(new EntityRef(3, 1))
				.WithCloneSource(new EntityRef(4, 0))
				.WithOverrides(overrides)
				.WithOwnership(EEntityOwnership.CLIENT)
				.WithDataSource(dataSource)
				.WithTransform(seed)
				.WithViewBinding(binding)
				.WithScope(EEntityScope.VISUAL_ONLY)
				.WithWorldId(9);

			Assert.AreSame(request, staged);
			Assert.AreEqual(new PrototypeRef("hero"), staged.Prototype.Value);
			Assert.AreEqual(new EntityRef(3, 1), staged.PreAllocatedRef.Value);
			Assert.AreEqual(new EntityRef(4, 0), staged.CloneSource.Value);
			Assert.AreSame(overrides, staged.Overrides);
			Assert.AreEqual(EEntityOwnership.CLIENT, staged.Ownership);
			Assert.AreSame(dataSource, staged.DataSource);
			Assert.AreEqual(seed.Position, staged.Transform.Value.Position);
			Assert.AreEqual("pool", staged.ViewBinding.Value.PoolKey);
			Assert.AreEqual(EEntityScope.VISUAL_ONLY, staged.Scope);
			Assert.AreEqual(9, staged.WorldId);

			staged.Reset();
			AssertDefaults(staged);

			SpawnRequest byId = new SpawnRequest().WithPrototype("hero");
			Assert.AreEqual(StableStringHash.Compute("hero"), byId.Prototype.Value.Hash);

			SpawnRequest one = new SpawnRequest().WithOverride(single);
			Assert.AreEqual(1, one.Overrides.Count);
			Assert.AreSame(single, one.Overrides[0]);

			SpawnRequest fresh = new SpawnRequest();
			Assert.AreSame(fresh, fresh.WithOwnership(EEntityOwnership.HOST));

			MethodInfo[] declared = typeof(SpawnRequest).GetMethods(
				BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
			Assert.AreEqual(13, declared.Count(method => !method.IsSpecialName), "SpawnRequest must declare exactly twelve builders plus Reset.");

			PropertyInfo[] properties = typeof(SpawnRequest).GetProperties();
			Assert.AreEqual(10, properties.Length);
			foreach (PropertyInfo property in properties)
			{
				Assert.IsNotNull(property.SetMethod, $"{property.Name} must have a setter.");
				Assert.IsFalse(property.SetMethod.IsPublic, $"{property.Name} must not be publicly settable.");
			}
		}

		[Test]
		public void ViewBindingRequestsAndTransformSeed_PreserveSurface()
		{
			Quaternion rotation = Quaternion.CreateFromYawPitchRoll(0.1f, 0.2f, 0.3f);
			TransformSeed seed = new TransformSeed(new Vector3(1, 2, 3), rotation);
			Assert.AreEqual(new Vector3(1, 2, 3), seed.Position);
			Assert.AreEqual(rotation, seed.Rotation);
			Assert.IsTrue(typeof(TransformSeed).GetField("Position").IsInitOnly);
			Assert.IsTrue(typeof(TransformSeed).GetField("Rotation").IsInitOnly);

			ViewBindingRequest byKey = new ViewBindingRequest("pool-key");
			Assert.AreEqual("pool-key", byKey.PoolKey);
			Assert.IsNull(byKey.ExistingView);
			Assert.IsNull(byKey.Parent);
			Assert.IsFalse(byKey.IsAdoption);

			object view = new object();
			object parent = new object();
			ViewBindingRequest adopt = new ViewBindingRequest(view, parent);
			Assert.IsNull(adopt.PoolKey);
			Assert.AreSame(view, adopt.ExistingView);
			Assert.AreSame(parent, adopt.Parent);
			Assert.IsTrue(adopt.IsAdoption);

			ViewBindingRequest keyedParent = new ViewBindingRequest("k", parent);
			Assert.AreSame(parent, keyedParent.Parent);
			Assert.IsFalse(keyedParent.IsAdoption);

			FieldInfo[] fields = typeof(ViewBindingRequest).GetFields(BindingFlags.Public | BindingFlags.Instance);
			Assert.AreEqual(3, fields.Length);
			foreach (FieldInfo field in fields)
			{
				Assert.IsTrue(field.IsInitOnly, $"{field.Name} must be readonly.");
			}
		}

		[Test]
		public void DescriptorContracts_PreserveMemberSignatures()
		{
			Type descriptor = typeof(IEntityDescriptor);
			Assert.AreEqual(3, descriptor.GetProperties().Length);
			Assert.AreSame(typeof(EntityRef), descriptor.GetProperty("Ref").PropertyType);
			Assert.AreSame(typeof(bool), descriptor.GetProperty("IsAlive").PropertyType);
			Assert.AreSame(typeof(object), descriptor.GetProperty("EntityObject").PropertyType);
			Assert.AreEqual(0, RealMethods(descriptor).Length);

			Type typedDescriptor = typeof(IEntityDescriptor<int>);
			Assert.IsTrue(typeof(IEntityDescriptor).IsAssignableFrom(typedDescriptor));
			Assert.AreSame(typeof(int), typedDescriptor.GetProperty("Entity").PropertyType);
			Assert.AreEqual(1, typedDescriptor.GetProperties().Length);

			Type components = typeof(IReadOnlyEntityWithComponents);
			Assert.AreEqual(1, components.GetProperties().Length);
			Assert.AreSame(typeof(bool), components.GetProperty("HasComponents").PropertyType);
			Assert.AreEqual(4, RealMethods(components).Length);

			MethodInfo hasComponentGeneric = Method(components, "HasComponent", new Type[0]);
			Assert.IsTrue(hasComponentGeneric.IsGenericMethodDefinition);
			AssertSignature(hasComponentGeneric, typeof(bool));

			MethodInfo hasComponentType = Method(components, "HasComponent", new Type[] { typeof(Type) });
			Assert.IsFalse(hasComponentType.IsGenericMethodDefinition);
			AssertSignature(hasComponentType, typeof(bool), typeof(Type));

			MethodInfo tryGetGeneric = GenericMethod(components, "TryGetComponent", 1);
			Assert.IsTrue(tryGetGeneric.GetParameters()[0].IsOut);
			AssertSignature(tryGetGeneric.MakeGenericMethod(typeof(int)), typeof(bool), typeof(int).MakeByRefType());

			MethodInfo tryGetType = Method(components, "TryGetComponent", new Type[] { typeof(Type), typeof(object).MakeByRefType() });
			Assert.IsTrue(tryGetType.GetParameters()[1].IsOut);
			AssertSignature(tryGetType, typeof(bool), typeof(Type), typeof(object).MakeByRefType());

			Type mutable = typeof(IEntityWithComponents);
			Assert.IsTrue(typeof(IReadOnlyEntityWithComponents).IsAssignableFrom(mutable));
			Assert.AreEqual(6, RealMethods(mutable).Length);

			AssertSignature(GenericMethod(mutable, "TryAddComponent", 1).MakeGenericMethod(typeof(int)), typeof(bool), typeof(int));
			AssertSignature(Method(mutable, "TryAddComponent", new Type[] { typeof(Type), typeof(object) }), typeof(bool), typeof(Type), typeof(object));
			AssertSignature(GenericMethod(mutable, "TryRemoveComponent", 0).MakeGenericMethod(typeof(int)), typeof(bool));
			AssertSignature(Method(mutable, "TryRemoveComponent", new Type[] { typeof(Type) }), typeof(bool), typeof(Type));
			AssertSignature(GenericMethod(mutable, "TryReplaceComponent", 1).MakeGenericMethod(typeof(int)), typeof(bool), typeof(int));
			AssertSignature(Method(mutable, "TryReplaceComponent", new Type[] { typeof(Type), typeof(object) }), typeof(bool), typeof(Type), typeof(object));

			Type debuggable = typeof(IDebuggableEntityDescriptor);
			Assert.AreEqual(2, debuggable.GetProperties().Length);
			Assert.AreSame(typeof(IEnumerable<Type>), debuggable.GetProperty("AllComponentTypes").PropertyType);
			Assert.AreSame(typeof(IEnumerable<object>), debuggable.GetProperty("AllComponents").PropertyType);

			Type readOnlyOwnership = typeof(IReadOnlyEntityWithOwnership);
			Assert.AreSame(typeof(EEntityOwnership), readOnlyOwnership.GetProperty("Ownership").PropertyType);
			Assert.IsNull(readOnlyOwnership.GetProperty("Ownership").SetMethod);

			Type ownership = typeof(IEntityWithOwnership);
			Assert.IsTrue(readOnlyOwnership.IsAssignableFrom(ownership));
			Assert.IsNotNull(ownership.GetProperty("Ownership").SetMethod);

			Type prototype = typeof(IEntityWithPrototype);
			Assert.AreEqual(2, prototype.GetProperties().Length);
			Assert.AreSame(typeof(bool), prototype.GetProperty("HasPrototype").PropertyType);
			Assert.AreSame(typeof(PrototypeRef), prototype.GetProperty("Prototype").PropertyType);

			Type readOnlyReusable = typeof(IReadOnlyReusableEntity);
			Assert.IsNull(readOnlyReusable.GetProperty("IsInStasis").SetMethod);

			Type reusable = typeof(IReusableEntity);
			Assert.IsTrue(readOnlyReusable.IsAssignableFrom(reusable));
			Assert.IsNotNull(reusable.GetProperty("IsInStasis").SetMethod);
		}

		[Test]
		public void ManagerAndRepositoryContracts_PreserveMemberSignatures()
		{
			Type readOnlyManager = typeof(IReadOnlyEntityManager);
			Assert.AreEqual(3, readOnlyManager.GetProperties().Length);
			Assert.AreEqual(4, RealMethods(readOnlyManager).Length);
			Assert.AreSame(typeof(int), readOnlyManager.GetProperty("WorldId").PropertyType);
			Assert.AreSame(typeof(IEnumerable<EntityRef>), readOnlyManager.GetProperty("AllRefs").PropertyType);
			Assert.AreSame(typeof(IEnumerable<IEntityDescriptor>), readOnlyManager.GetProperty("AllEntities").PropertyType);
			AssertSignature(Method(readOnlyManager, "HasEntity"), typeof(bool), typeof(EntityRef));
			AssertSignature(Method(readOnlyManager, "TryGetEntity"), typeof(bool), typeof(EntityRef), typeof(IEntityDescriptor).MakeByRefType());
			Assert.IsTrue(Method(readOnlyManager, "TryGetEntity").GetParameters()[1].IsOut);
			AssertSignature(Method(readOnlyManager, "IsRegistered"), typeof(bool), typeof(EntityRef));
			AssertSignature(Method(readOnlyManager, "TryGetEntityById"), typeof(bool), typeof(long), typeof(IEntityDescriptor).MakeByRefType());
			Assert.IsTrue(Method(readOnlyManager, "TryGetEntityById").GetParameters()[1].IsOut);

			Type manager = typeof(IEntityManager);
			Assert.IsTrue(readOnlyManager.IsAssignableFrom(manager));
			Assert.IsTrue(typeof(IDisposable).IsAssignableFrom(manager));
			Assert.AreEqual(3, RealMethods(manager).Length);
			AssertSignature(Method(manager, "Spawn"), typeof(EntityRef), typeof(SpawnRequest));
			AssertSignature(
				Method(manager, "TrySpawn"),
				typeof(bool),
				typeof(SpawnRequest),
				typeof(IEntityDescriptor).MakeByRefType(),
				typeof(SpawnError).MakeByRefType());
			Assert.IsTrue(Method(manager, "TrySpawn").GetParameters()[1].IsOut);
			Assert.IsTrue(Method(manager, "TrySpawn").GetParameters()[2].IsOut);
			AssertSignature(Method(manager, "TryDespawn"), typeof(bool), typeof(EntityRef));

			Type withPrototypes = typeof(IEntityManagerWithPrototypes);
			Assert.IsTrue(manager.IsAssignableFrom(withPrototypes));
			Assert.AreSame(typeof(IPrototypeRepository), withPrototypes.GetProperty("Prototypes").PropertyType);

			Type repository = typeof(IPrototypeRepository);
			Assert.AreEqual(1, repository.GetProperties().Length);
			Assert.AreEqual(4, RealMethods(repository).Length);
			Assert.AreSame(typeof(IEnumerable<PrototypeRef>), repository.GetProperty("AllPrototypes").PropertyType);
			AssertSignature(Method(repository, "HasPrototype"), typeof(bool), typeof(PrototypeRef));
			AssertSignature(Method(repository, "TryGetPrototype"), typeof(bool), typeof(PrototypeRef), typeof(object).MakeByRefType());
			Assert.IsTrue(Method(repository, "TryGetPrototype").GetParameters()[1].IsOut);
			AssertSignature(Method(repository, "TryAddPrototype"), typeof(bool), typeof(PrototypeRef), typeof(object));
			AssertSignature(Method(repository, "TryRemovePrototype"), typeof(bool), typeof(PrototypeRef));

			Type typedRepository = typeof(IPrototypeRepository<int>);
			Assert.IsTrue(repository.IsAssignableFrom(typedRepository));
			Assert.AreEqual(2, RealMethods(typedRepository).Length);
			Assert.AreEqual(1, typedRepository.GetProperties().Length);
			AssertSignature(
				Method(typedRepository, "TryGetPrototype", new Type[] { typeof(PrototypeRef), typeof(int).MakeByRefType() }),
				typeof(bool),
				typeof(PrototypeRef),
				typeof(int).MakeByRefType());
			AssertSignature(
				Method(typedRepository, "TryAddPrototype", new Type[] { typeof(PrototypeRef), typeof(int) }),
				typeof(bool),
				typeof(PrototypeRef),
				typeof(int));
			Assert.AreSame(typeof(IEnumerable<PrototypeRef>), typedRepository.GetProperty("AllPrototypes").PropertyType);
		}

		private static void AssertDefaults(SpawnRequest request)
		{
			Assert.IsNull(request.Prototype);
			Assert.IsNull(request.PreAllocatedRef);
			Assert.IsNull(request.CloneSource);
			Assert.IsNull(request.Overrides);
			Assert.AreEqual(EEntityOwnership.NONE, request.Ownership);
			Assert.IsNull(request.DataSource);
			Assert.IsNull(request.Transform);
			Assert.IsNull(request.ViewBinding);
			Assert.AreEqual(EEntityScope.REPLICATED, request.Scope);
			Assert.AreEqual(-1, request.WorldId);
		}

		private static MethodInfo[] RealMethods(Type contract)
		{
			// Auto-property accessors are special-name methods; the contract
			// surface is pinned by real declared methods only.
			return contract.GetMethods().Where(method => !method.IsSpecialName).ToArray();
		}

		private static MethodInfo Method(Type contract, string name)
		{
			MethodInfo[] matches = RealMethods(contract).Where(method => method.Name == name).ToArray();
			Assert.AreEqual(1, matches.Length, $"{contract.Name}.{name} must be declared exactly once.");
			return matches[0];
		}

		private static MethodInfo Method(Type contract, string name, Type[] parameterTypes)
		{
			MethodInfo[] matches = RealMethods(contract)
				.Where(method => method.Name == name)
				.Where(method => method.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual(parameterTypes))
				.ToArray();
			Assert.AreEqual(1, matches.Length, $"{contract.Name}.{name} with the pinned parameter types must be declared exactly once.");
			return matches[0];
		}

		private static MethodInfo GenericMethod(Type contract, string name, int parameterCount)
		{
			MethodInfo[] matches = RealMethods(contract)
				.Where(method => method.Name == name)
				.Where(method => method.IsGenericMethodDefinition)
				.Where(method => method.GetParameters().Length == parameterCount)
				.ToArray();
			Assert.AreEqual(1, matches.Length, $"{contract.Name}.{name} with {parameterCount} parameter(s) must be declared exactly once as generic.");
			return matches[0];
		}

		private static void AssertSignature(MethodInfo method, Type returnType, params Type[] parameterTypes)
		{
			Assert.IsNotNull(method, "Method must exist.");
			Assert.AreSame(returnType, method.ReturnType, $"{method.Name} return type mismatch.");
			Type[] actual = method.GetParameters().Select(parameter => parameter.ParameterType).ToArray();
			CollectionAssert.AreEqual(parameterTypes, actual, $"{method.Name} parameter mismatch.");
		}
	}
}