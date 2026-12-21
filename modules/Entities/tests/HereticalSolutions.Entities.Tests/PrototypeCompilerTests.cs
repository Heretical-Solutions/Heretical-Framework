using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Prototypes;

namespace HereticalSolutions.Entities.Tests
{
	public struct AmmoComponent
	{
		public int Clip;
		public int Reserve;
	}

	public struct FireModeComponent
	{
		public string Mode;
		public float Rate;
	}

	/// <summary>
	/// Prototype compiler behaviour (PT1–PT8): parsing, multi-level inheritance,
	/// tag additivity, field merge, cycles, missing parents, unknown types,
	/// end-to-end spawn via the Arch backend.
	/// </summary>
	public class PrototypeCompilerTests
	{
		private ComponentFactoryRegistry factories;

		[SetUp]
		public void SetUp()
		{
			factories = new ComponentFactoryRegistry();
			factories.Register(new ReflectionComponentFactory<AmmoComponent>("Ammo"));
			factories.Register(new ReflectionComponentFactory<FireModeComponent>("FireMode"));
		}

		[Test]
		public void PT1_SimplePrototype_Parses()
		{
			var result = Compile(@"{ ""id"": ""a"", ""components"": [ { ""type"": ""Ammo"", ""Clip"": 30 } ] }");

			Assert.AreEqual(1, result.Count);
			Assert.AreEqual("a", result[0].Ref.Id);
			Assert.AreEqual(1, result[0].Plans.Count);
			Assert.AreEqual(30, result[0].Plans[0].Fields["Clip"].ToObject<int>());
		}

		[Test]
		public void PT2_MultiLevelInheritance_ChildOverridesParentFields()
		{
			var result = Compile(
				@"{ ""id"": ""base"", ""components"": [ { ""type"": ""Ammo"", ""Clip"": 10, ""Reserve"": 50 } ] }",
				@"{ ""id"": ""mid"", ""parent"": ""base"", ""components"": [ { ""type"": ""Ammo"", ""Clip"": 20 } ] }",
				@"{ ""id"": ""leaf"", ""parent"": ""mid"", ""components"": [ { ""type"": ""Ammo"", ""Reserve"": 99 } ] }");

			var leaf = result.Find(p => p.Ref.Id == "leaf");

			Assert.AreEqual(1, leaf.Plans.Count, "Same-type components merge, not duplicate");
			Assert.AreEqual(20, leaf.Plans[0].Fields["Clip"].ToObject<int>(), "mid wins over base");
			Assert.AreEqual(99, leaf.Plans[0].Fields["Reserve"].ToObject<int>(), "leaf wins over mid");
		}

		[Test]
		public void PT3_Tags_AreAdditiveWithoutDuplicates()
		{
			var result = Compile(
				@"{ ""id"": ""base"", ""tags"": [""a"", ""b""] }",
				@"{ ""id"": ""leaf"", ""parent"": ""base"", ""tags"": [""b"", ""c""] }");

			var leaf = result.Find(p => p.Ref.Id == "leaf");

			CollectionAssert.AreEquivalent(new[] { "a", "b", "c" }, leaf.Tags);
		}

		[Test]
		public void PT4_InheritanceCycle_IsALoudError()
		{
			Assert.Throws<PrototypeCompilationException>(() => Compile(
				@"{ ""id"": ""a"", ""parent"": ""b"" }",
				@"{ ""id"": ""b"", ""parent"": ""a"" }"));
		}

		[Test]
		public void PT5_MissingParent_IsALoudError()
		{
			Assert.Throws<PrototypeCompilationException>(() => Compile(
				@"{ ""id"": ""a"", ""parent"": ""ghost"" }"));
		}

		[Test]
		public void PT6_UnknownComponentType_IsALoudError()
		{
			var exception = Assert.Throws<PrototypeCompilationException>(() => Compile(
				@"{ ""id"": ""a"", ""components"": [ { ""type"": ""NotRegistered"" } ] }"));

			StringAssert.Contains("NotRegistered", exception.Message);
		}

		[Test]
		public void PT7_ReflectionFactory_MapsFieldsAndRejectsUnknownFields()
		{
			var factory = new ReflectionComponentFactory<AmmoComponent>("Ammo");

			Assert.IsTrue(factory.TryBuild(
				new Newtonsoft.Json.Linq.JObject
				{
					["Clip"] = 7,
					["Reserve"] = 42
				},
				out object component));

			Assert.AreEqual(7, ((AmmoComponent)component).Clip);
			Assert.AreEqual(42, ((AmmoComponent)component).Reserve);

			Assert.IsFalse(factory.TryBuild(
				new Newtonsoft.Json.Linq.JObject { ["NoSuchField"] = 1 },
				out _));
		}

		[Test]
		public void PT8_EndToEnd_CompiledPrototypeSpawnsThroughArchBackend()
		{
			var compiled = Compile(
				@"{ ""id"": ""base"", ""components"": [ { ""type"": ""Ammo"", ""Clip"": 10, ""Reserve"": 50 } ] }",
				@"{ ""id"": ""rifle"", ""parent"": ""base"", ""components"": [ { ""type"": ""FireMode"", ""Mode"": ""auto"", ""Rate"": 0.1 } ] }");

			using var manager = new ArchECSEntityManager();

			PrototypeRegistrar.RegisterAll(compiled, factories, manager.Prototypes);

			bool ok = manager.TrySpawn(
				new SpawnRequest().WithPrototype("rifle"),
				out var descriptor,
				out var error);

			Assert.IsTrue(ok, error.ToString());

			var components = (IEntityWithComponents)descriptor;
			Assert.IsTrue(components.TryGetComponent<AmmoComponent>(out var ammo));
			Assert.AreEqual(10, ammo.Clip);
			Assert.IsTrue(components.TryGetComponent<FireModeComponent>(out var fireMode));
			Assert.AreEqual("auto", fireMode.Mode);
		}

		private List<CompiledPrototype> Compile(params string[] jsonDocuments)
		{
			return new PrototypeCompiler(factories).Compile(jsonDocuments);
		}
	}
}