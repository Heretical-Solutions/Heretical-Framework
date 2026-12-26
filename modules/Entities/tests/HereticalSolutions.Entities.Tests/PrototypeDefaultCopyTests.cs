using System;

using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Prototypes;

namespace HereticalSolutions.Entities.Tests
{
	public class PrototypeBagComponent
	{
		public List<int> Items = new List<int>();
	}

	public class PrototypeImmutableConfigComponent
	{
		public string Name;
	}

	public struct PrototypeVectorComponent
	{
		public int X;
		public int Y;
	}

	/// <summary>
	/// Prototype-default copy behaviour (PD1–PD7): class-valued defaults are
	/// rejected at spawn without a registered policy, materialized independently
	/// per spawn through a deep-copy policy, promoted shared only when
	/// explicitly declared shared immutable, and validated against copier
	/// contract failures — including through the full compile-and-register
	/// pipeline.
	/// </summary>
	public class PrototypeDefaultCopyTests
	{
		private BagCopier bagCopier;

		private PrototypeDefaultPolicies policies;

		[SetUp]
		public void SetUp()
		{
			bagCopier = new BagCopier();
			policies = new PrototypeDefaultPolicies();
			policies.RegisterCopier<PrototypeBagComponent>(bagCopier);
		}

		[Test]
		public void PD1_ClassDefault_WithoutPolicy_Rejected()
		{
			using var manager = new ArchECSEntityManager();

			manager.Prototypes.TryAddPrototype(
				new PrototypeRef("bag"),
				(object)new List<object> { new PrototypeBagComponent { Items = { 1, 2 } } });

			bool ok = manager.TrySpawn(
				new SpawnRequest().WithPrototype("bag"),
				out _,
				out var error);

			Assert.IsFalse(ok);
			Assert.AreEqual(ESpawnStage.PROTOTYPE_APPLICATION, error.FailedStage);
			StringAssert.Contains("class-valued default", error.Reason);
		}

		[Test]
		public void PD2_ClassDefault_Copier_SpawnsMutateIndependently()
		{
			using var manager = new ArchECSEntityManager(defaultPolicies: policies);

			manager.Prototypes.TryAddPrototype(
				new PrototypeRef("bag"),
				(object)new List<object> { new PrototypeBagComponent { Items = { 1, 2 } } });

			var first = SpawnBag(manager, "bag");
			var second = SpawnBag(manager, "bag");

			manager.World.Get<PrototypeBagComponent>(first.Entity).Items.Add(3);

			Assert.AreEqual(3, manager.World.Get<PrototypeBagComponent>(first.Entity).Items.Count);
			Assert.AreEqual(2, manager.World.Get<PrototypeBagComponent>(second.Entity).Items.Count);

			manager.Prototypes.TryGetPrototype(new PrototypeRef("bag"), out var prototypeValue);
			var storedDefault = (IReadOnlyList<object>)prototypeValue;
			Assert.AreEqual(2, ((PrototypeBagComponent)storedDefault[0]).Items.Count);

			Assert.AreEqual(2, bagCopier.CopyCount);
		}

		[Test]
		public void PD3_ClassDefault_SharedImmutable_Promoted()
		{
			policies.RegisterSharedImmutable<PrototypeImmutableConfigComponent>();

			using var manager = new ArchECSEntityManager(defaultPolicies: policies);

			var config = new PrototypeImmutableConfigComponent { Name = "Shared" };

			manager.Prototypes.TryAddPrototype(
				new PrototypeRef("config"),
				(object)new List<object> { config });

			var first = SpawnBag(manager, "config");
			var second = SpawnBag(manager, "config");

			Assert.AreSame(
				manager.World.Get<PrototypeImmutableConfigComponent>(first.Entity),
				manager.World.Get<PrototypeImmutableConfigComponent>(second.Entity));

			manager.Prototypes.TryGetPrototype(new PrototypeRef("config"), out var prototypeValue);
			Assert.AreSame(
				config,
				((IReadOnlyList<object>)prototypeValue)[0]);
		}

		[Test]
		public void PD4_Copier_WrongType_Fails()
		{
			var wrongTypePolicies = new PrototypeDefaultPolicies();
			wrongTypePolicies.RegisterCopier<PrototypeBagComponent>(new WrongTypeCopier());

			using var manager = new ArchECSEntityManager(defaultPolicies: wrongTypePolicies);

			manager.Prototypes.TryAddPrototype(
				new PrototypeRef("bag"),
				(object)new List<object> { new PrototypeBagComponent() });

			bool ok = manager.TrySpawn(
				new SpawnRequest().WithPrototype("bag"),
				out _,
				out var error);

			Assert.IsFalse(ok);
			StringAssert.Contains("mismatched type", error.Reason);
		}

		[Test]
		public void PD5_Copier_Null_Fails()
		{
			var nullPolicies = new PrototypeDefaultPolicies();
			nullPolicies.RegisterCopier<PrototypeBagComponent>(new NullCopier());

			using var manager = new ArchECSEntityManager(defaultPolicies: nullPolicies);

			manager.Prototypes.TryAddPrototype(
				new PrototypeRef("bag"),
				(object)new List<object> { new PrototypeBagComponent() });

			bool ok = manager.TrySpawn(
				new SpawnRequest().WithPrototype("bag"),
				out _,
				out var error);

			Assert.IsFalse(ok);
			StringAssert.Contains("mismatched type", error.Reason);
		}

		[Test]
		public void PD6_ValueTypeAndClassDefaults_Together()
		{
			using var manager = new ArchECSEntityManager(defaultPolicies: policies);

			manager.Prototypes.TryAddPrototype(
				new PrototypeRef("mixed"),
				(object)new List<object>
				{
					new PrototypeVectorComponent { X = 3, Y = 4 },
					new PrototypeBagComponent { Items = { 7 } }
				});

			var entity = SpawnBag(manager, "mixed");

			Assert.AreEqual(
				new PrototypeVectorComponent { X = 3, Y = 4 },
				manager.World.Get<PrototypeVectorComponent>(entity.Entity));

			Assert.AreEqual(1, manager.World.Get<PrototypeBagComponent>(entity.Entity).Items.Count);
			Assert.AreEqual(1, bagCopier.CopyCount);
		}

		[Test]
		public void PD7_RegistrarPipeline_ClassDefaultSpawnsIndependently()
		{
			var factories = new ComponentFactoryRegistry();
			factories.Register(new ReflectionComponentFactory<PrototypeBagComponent>("Bag"));

			var compiled = new PrototypeCompiler(factories).Compile(new[]
			{
				@"{ ""id"": ""grunt"", ""components"": [ { ""type"": ""Bag"", ""Items"": [1, 2] } ] }"
			});

			using var manager = new ArchECSEntityManager(defaultPolicies: policies);

			PrototypeRegistrar.RegisterAll(compiled, factories, manager.Prototypes);

			var first = SpawnBag(manager, "grunt");
			var second = SpawnBag(manager, "grunt");

			manager.World.Get<PrototypeBagComponent>(first.Entity).Items.Add(3);

			Assert.AreEqual(3, manager.World.Get<PrototypeBagComponent>(first.Entity).Items.Count);
			Assert.AreEqual(2, manager.World.Get<PrototypeBagComponent>(second.Entity).Items.Count);
		}

		private static ArchECSEntityDescriptor SpawnBag(AEntityManager manager, string prototypeId)
		{
			bool ok = manager.TrySpawn(
				new SpawnRequest().WithPrototype(prototypeId),
				out var descriptor,
				out var error);

			Assert.IsTrue(ok, error.ToString());
			return (ArchECSEntityDescriptor)descriptor;
		}

		private sealed class BagCopier : IComponentCopier
		{
			public int CopyCount;

			public object Copy(object prototypeDefault)
			{
				var source = (PrototypeBagComponent)prototypeDefault;
				var copy = new PrototypeBagComponent();
				copy.Items.AddRange(source.Items);
				CopyCount++;
				return copy;
			}
		}

		private sealed class WrongTypeCopier : IComponentCopier
		{
			public object Copy(object prototypeDefault)
			{
				return new PrototypeVectorComponent();
			}
		}

		private sealed class NullCopier : IComponentCopier
		{
			public object Copy(object prototypeDefault)
			{
				return null;
			}
		}
	}
}