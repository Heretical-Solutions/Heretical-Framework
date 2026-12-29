using System;

using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Record immutability contracts (IT1–IT13): reference payloads require a
	/// deep-freeze/canonicalization policy or are rejected, published records
	/// are frozen against later caller mutation, live entity references are
	/// rejected anywhere in the component's value graph, and built-in value,
	/// string, and immutable value-graph payloads are accepted without a policy.
	/// </summary>
	public class FlyweightImmutabilityTests
	{
		private const uint MovementId = 1;

		private const uint LoadoutId = 2;

		private const string Domain = "TestDomain";

		private IntrinsicRegistry registry;

		private IntrinsicDefinitionId grunt;

		[SetUp]
		public void SetUp()
		{
			registry = new IntrinsicRegistry();
			registry.RegisterComponent<FlyweightMovementConfig>(MovementId, Domain);
			grunt = new IntrinsicDefinitionId("Unit.Orc.Grunt");
		}

		[Test]
		public void IT1_ClassPayload_WithoutPolicy_Rejected()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<FlyweightLoadout>(LoadoutId, Domain));
		}

		[Test]
		public void IT2_MutableStructField_WithoutPolicy_Rejected()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<FlyweightBagWrapper>(LoadoutId, Domain));
		}

		[Test]
		public void IT3_EntityRefComponent_Rejected()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<EntityRef>(LoadoutId, Domain));
		}

		[Test]
		public void IT4_UniverseEntityRefComponent_Rejected()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<UniverseEntityRef>(LoadoutId, Domain));
		}

		[Test]
		public void IT5_StructWrappingEntityRef_Rejected()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<FlyweightEntityRefHolder>(LoadoutId, Domain));
		}

		[Test]
		public void IT6_StructWrappingUniverseEntityRef_Rejected()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<FlyweightUniverseRefHolder>(LoadoutId, Domain));
		}

		[Test]
		public void IT7_ClassWithEntityRefField_Rejected_EvenWithPolicy()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<FlyweightEntityRefBag>(
					LoadoutId, Domain, new CopyingLoadoutPolicy()));
		}

		[Test]
		public void IT8_PolicyFreeze_CallerMutationCannotAlterRecord()
		{
			var policy = new CopyingLoadoutPolicy();
			registry.RegisterComponent<FlyweightLoadout>(LoadoutId, Domain, policy);

			var source = new FlyweightLoadout { Items = { "Axe" } };
			var record = registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(LoadoutId, source)
			});

			source.Items.Add("MutatedAfterPublish");

			Assert.AreEqual(1, policy.FreezeCount);

			ref readonly var stored = ref registry.GetComponent<FlyweightLoadout>(record, LoadoutId);
			CollectionAssert.AreEqual(new[] { "Axe" }, stored.Items);
			Assert.AreNotSame(source, stored);
		}

		[Test]
		public void IT9_PolicyFreeze_WrongType_Throws()
		{
			registry.RegisterComponent<FlyweightLoadout>(LoadoutId, Domain, new WrongTypeFreezePolicy());

			Assert.Throws<ArgumentException>(() => registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(LoadoutId, new FlyweightLoadout())
			}));
		}

		[Test]
		public void IT10_PolicyCanonicalBytes_Null_Throws()
		{
			registry.RegisterComponent<FlyweightLoadout>(LoadoutId, Domain, new NullCanonicalPolicy());

			Assert.Throws<ArgumentException>(() => registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(LoadoutId, new FlyweightLoadout())
			}));
		}

		[Test]
		public void IT11_BuiltInPayloads_Accepted_WithoutPolicy()
		{
			registry.RegisterComponent<FlyweightNamedTag>(10, Domain);
			registry.RegisterComponent<FlyweightNestedConfig>(11, Domain);
			registry.RegisterComponent<FlyweightEnumTag>(12, Domain);

			var record = registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 1f }),
				new IntrinsicComponentEntry(10, new FlyweightNamedTag { Name = "Tag" }),
				new IntrinsicComponentEntry(11, new FlyweightNestedConfig
				{
					Movement = new FlyweightMovementConfig { Speed = 2f },
					Level = 3
				}),
				new IntrinsicComponentEntry(12, new FlyweightEnumTag { Rarity = FlyweightRarity.Rare })
			});

			ref readonly var tag = ref registry.GetComponent<FlyweightNamedTag>(record, 10);
			Assert.AreEqual("Tag", tag.Name);

			ref readonly var nested = ref registry.GetComponent<FlyweightNestedConfig>(record, 11);
			Assert.AreEqual(2f, nested.Movement.Speed);
			Assert.AreEqual(3, nested.Level);

			ref readonly var enumTag = ref registry.GetComponent<FlyweightEnumTag>(record, 12);
			Assert.AreEqual(FlyweightRarity.Rare, enumTag.Rarity);
		}

		[Test]
		public void IT12_PolicyForBuiltInPayload_Throws()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<FlyweightMovementConfig>(
					MovementId + 100, Domain, new CopyingLoadoutPolicy()));
		}

		[Test]
		public void IT13_ImmutableReferencePayload_PromotedViaPolicy()
		{
			registry.RegisterComponent<FlyweightImmutableConfig>(
				LoadoutId, Domain, new ImmutableConfigPolicy());

			var config = new FlyweightImmutableConfig(42);
			var record = registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(LoadoutId, config)
			});

			ref readonly var stored = ref registry.GetComponent<FlyweightImmutableConfig>(record, LoadoutId);
			Assert.AreEqual(42, stored.Value);
			Assert.AreSame(config, stored);
		}

		[Test]
		public void IT14_PolicyClassWithEntityRefList_Rejected()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<FlyweightEntityRefListPayload>(
					LoadoutId, Domain, new PassthroughPolicy()));
		}

		[Test]
		public void IT15_PolicyClassWithEntityRefArray_Rejected()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<FlyweightEntityRefArrayPayload>(
					LoadoutId, Domain, new PassthroughPolicy()));
		}

		[Test]
		public void IT16_StructWithIntPtrField_RejectedAsBuiltIn_RequiresPolicy()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<FlyweightPointerTag>(LoadoutId, Domain));

			registry.RegisterComponent<FlyweightPointerTag>(
				LoadoutId, Domain, new PassthroughPolicy());

			var record = registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(LoadoutId, new FlyweightPointerTag { Handle = new IntPtr(7) })
			});

			ref readonly var stored = ref registry.GetComponent<FlyweightPointerTag>(record, LoadoutId);
			Assert.AreEqual(new IntPtr(7), stored.Handle);
		}
	}
}