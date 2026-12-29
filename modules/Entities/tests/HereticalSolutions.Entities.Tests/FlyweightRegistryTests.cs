using System;

using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Intrinsic registry core behaviour (RT1–RT21): registration contracts,
	/// publish/resolve/read, retained revisions, definition-versus-revision
	/// resolution, identity validation across registries, content-hash identity,
	/// unboxed typed reads, and stable-phase read validity.
	/// </summary>
	public class FlyweightRegistryTests
	{
		private const uint MovementId = 1;

		private const uint TagId = 2;

		private const uint LoadoutId = 3;

		private const uint NestedId = 4;

		private const uint EnumTagId = 5;

		private const string Domain = "TestDomain";

		private IntrinsicRegistry registry;

		private CopyingLoadoutPolicy loadoutPolicy;

		private IntrinsicDefinitionId grunt;

		[SetUp]
		public void SetUp()
		{
			registry = new IntrinsicRegistry();
			loadoutPolicy = new CopyingLoadoutPolicy();

			registry.RegisterComponent<FlyweightMovementConfig>(MovementId, Domain);
			registry.RegisterComponent<string>(TagId, Domain);
			registry.RegisterComponent<FlyweightLoadout>(LoadoutId, Domain, loadoutPolicy);
			registry.RegisterComponent<FlyweightNestedConfig>(NestedId, Domain);
			registry.RegisterComponent<FlyweightEnumTag>(EnumTagId, Domain);

			grunt = new IntrinsicDefinitionId("Unit.Orc.Grunt");
		}

		[Test]
		public void RT1_Register_Publish_Read()
		{
			var record = registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 5.5f, Footwear = 2 }),
				new IntrinsicComponentEntry(TagId, "Grunt"),
				new IntrinsicComponentEntry(LoadoutId, new FlyweightLoadout { Items = { "Axe", "Shield" } })
			});

			Assert.IsTrue(record.IsValid);
			Assert.AreEqual(1, record.Revision);

			Assert.IsTrue(registry.TryResolve(record, out var info));
			Assert.AreEqual(grunt, info.DefinitionId);
			Assert.AreEqual(1u, info.Revision);
			Assert.AreEqual(32, info.ContentHash.Length);

			ref readonly var movement = ref registry.GetComponent<FlyweightMovementConfig>(record, MovementId);
			Assert.AreEqual(5.5f, movement.Speed);
			Assert.AreEqual(2, movement.Footwear);

			ref readonly var tag = ref registry.GetComponent<string>(record, TagId);
			Assert.AreEqual("Grunt", tag);

			ref readonly var loadout = ref registry.GetComponent<FlyweightLoadout>(record, LoadoutId);
			CollectionAssert.AreEqual(new[] { "Axe", "Shield" }, loadout.Items);
		}

		[Test]
		public void RT2_DefaultReference_Invalid()
		{
			Assert.IsFalse(default(IntrinsicRef).IsValid);
			Assert.IsFalse(IntrinsicRef.None.IsValid);
			Assert.IsFalse(registry.TryResolve(IntrinsicRef.None, out _));

			Assert.Throws<InvalidOperationException>(
				() => registry.GetComponent<FlyweightMovementConfig>(IntrinsicRef.None, MovementId));

			Assert.Throws<InvalidOperationException>(
				() => registry.AcquireLease(IntrinsicRef.None));

			Assert.IsFalse(registry.TryRetire(IntrinsicRef.None));
		}

		[Test]
		public void RT3_WrongRegistry_Rejected()
		{
			var other = new IntrinsicRegistry();
			other.RegisterComponent<FlyweightMovementConfig>(MovementId, Domain);
			other.RegisterComponent<string>(TagId, Domain);
			other.RegisterComponent<FlyweightLoadout>(LoadoutId, Domain, new CopyingLoadoutPolicy());

			var record = registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 1f }),
				new IntrinsicComponentEntry(TagId, "T"),
				new IntrinsicComponentEntry(LoadoutId, new FlyweightLoadout())
			});

			Assert.IsFalse(other.TryResolve(record, out _));
			Assert.Throws<InvalidOperationException>(
				() => other.GetComponent<FlyweightMovementConfig>(record, MovementId));
			Assert.Throws<InvalidOperationException>(
				() => other.AcquireLease(record));
			Assert.IsFalse(other.TryRetire(record));

			var otherRecord = other.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 2f }),
				new IntrinsicComponentEntry(TagId, "T"),
				new IntrinsicComponentEntry(LoadoutId, new FlyweightLoadout())
			});

			Assert.AreNotEqual(record.RegistryEpoch, otherRecord.RegistryEpoch);
			Assert.IsTrue(other.TryResolve(otherRecord, out _));
		}

		[Test]
		public void RT4_PublishRevision_RetainsOldRevision()
		{
			var first = registry.Publish(grunt, MovementEntry(1f));

			var second = registry.PublishRevision(grunt, MovementEntry(2f));

			Assert.AreEqual(2u, second.Revision);
			Assert.AreNotEqual(first, second);

			Assert.IsTrue(registry.TryResolve(first, out var firstInfo));
			Assert.AreEqual(1u, firstInfo.Revision);
			ref readonly var firstMovement = ref registry.GetComponent<FlyweightMovementConfig>(first, MovementId);
			Assert.AreEqual(1f, firstMovement.Speed);

			ref readonly var secondMovement = ref registry.GetComponent<FlyweightMovementConfig>(second, MovementId);
			Assert.AreEqual(2f, secondMovement.Speed);

			Assert.IsTrue(registry.TryResolve(grunt, 1, out var resolvedFirst));
			Assert.AreEqual(first, resolvedFirst);
			Assert.IsTrue(registry.TryResolve(grunt, 2, out var resolvedSecond));
			Assert.AreEqual(second, resolvedSecond);
			Assert.IsFalse(registry.TryResolve(grunt, 3, out _));

			Assert.Throws<KeyNotFoundException>(
				() => registry.GetComponent<FlyweightMovementConfig>(resolvedFirst, TagId));
		}

		[Test]
		public void RT5_Publish_SameDefinition_Twice_Throws()
		{
			registry.Publish(grunt, MovementEntry(1f));

			Assert.Throws<InvalidOperationException>(
				() => registry.Publish(grunt, MovementEntry(2f)));
		}

		[Test]
		public void RT6_PublishRevision_UnknownDefinition_Throws()
		{
			Assert.Throws<InvalidOperationException>(
				() => registry.PublishRevision(new IntrinsicDefinitionId("Unit.None"), MovementEntry(1f)));
		}

		[Test]
		public void RT7_PublishRevision_AfterRetireLatest_Throws()
		{
			var record = registry.Publish(grunt, MovementEntry(1f));

			Assert.IsTrue(registry.TryRetire(record));

			Assert.Throws<InvalidOperationException>(
				() => registry.PublishRevision(grunt, MovementEntry(2f)));
		}

		[Test]
		public void RT8_DuplicateComponentId_Throws()
		{
			Assert.Throws<ArgumentException>(() => registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig()),
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig())
			}));
		}

		[Test]
		public void RT9_UnregisteredComponentId_Throws()
		{
			Assert.Throws<ArgumentException>(() => registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(999, new FlyweightMovementConfig())
			}));
		}

		[Test]
		public void RT10_TypeMismatch_Throws()
		{
			Assert.Throws<ArgumentException>(() => registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, "not a movement")
			}));
		}

		[Test]
		public void RT11_NullValue_Throws()
		{
			Assert.Throws<ArgumentException>(() => registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, null)
			}));
		}

		[Test]
		public void RT12_MixedDomains_Throws()
		{
			registry.RegisterComponent<FlyweightNamedTag>(TagId + 100, "OtherDomain");

			Assert.Throws<ArgumentException>(() => registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig()),
				new IntrinsicComponentEntry(TagId + 100, new FlyweightNamedTag())
			}));
		}

		[Test]
		public void RT13_EmptyComponents_Throws()
		{
			Assert.Throws<ArgumentException>(
				() => registry.Publish(grunt, new List<IntrinsicComponentEntry>()));
		}

		[Test]
		public void RT14_ReservedComponentId_Throws()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<FlyweightMovementConfig>(0, Domain));
		}

		[Test]
		public void RT15_EmptyDomain_Throws()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<FlyweightMovementConfig>(77, " "));
		}

		[Test]
		public void RT16_IdempotentReregistration_Succeeds()
		{
			registry.RegisterComponent<FlyweightMovementConfig>(MovementId, Domain);

			var record = registry.Publish(grunt, MovementEntry(3f));
			ref readonly var movement = ref registry.GetComponent<FlyweightMovementConfig>(record, MovementId);
			Assert.AreEqual(3f, movement.Speed);
		}

		[Test]
		public void RT17_ConflictingSchemaId_Throws()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<FlyweightNamedTag>(MovementId, Domain));
		}

		[Test]
		public void RT18_TypeUnderTwoSchemaIds_Throws()
		{
			Assert.Throws<ArgumentException>(
				() => registry.RegisterComponent<FlyweightMovementConfig>(MovementId + 100, Domain));
		}

		[Test]
		public void RT19_ContentHash_StableAndDistinct()
		{
			var first = registry.Publish(grunt, MovementEntry(1f));
			var second = registry.PublishRevision(grunt, MovementEntry(2f));

			registry.TryResolve(first, out var firstInfo);
			registry.TryResolve(first, out var firstInfoAgain);
			CollectionAssert.AreEqual(firstInfo.ContentHash, firstInfoAgain.ContentHash);

			registry.TryResolve(second, out var secondInfo);
			Assert.IsFalse(
				StructComparers.AreEqual(firstInfo.ContentHash, secondInfo.ContentHash),
				"Different revisions must hash differently");

			var otherDefinition = registry.Publish(
				new IntrinsicDefinitionId("Unit.Orc.Warlord"), MovementEntry(1f));
			registry.TryResolve(otherDefinition, out var otherInfo);
			Assert.IsFalse(
				StructComparers.AreEqual(firstInfo.ContentHash, otherInfo.ContentHash),
				"Different definitions must hash differently");
		}

		[Test]
		public void RT20_TypedRead_DoesNotBox()
		{
			var record = registry.Publish(grunt, MovementEntry(7f));

			ref readonly var warm = ref registry.GetComponent<FlyweightMovementConfig>(record, MovementId);
			Assert.AreEqual(7f, warm.Speed);

			long before = GC.GetAllocatedBytesForCurrentThread();
			ref readonly var movement = ref registry.GetComponent<FlyweightMovementConfig>(record, MovementId);
			long after = GC.GetAllocatedBytesForCurrentThread();

			Assert.AreEqual(0, after - before, "Typed reads must not allocate");
			Assert.AreEqual(7f, movement.Speed);
		}

		[Test]
		public void RT21_StablePhaseRead_RemainsValid()
		{
			var record = registry.Publish(grunt, MovementEntry(4f));

			ref readonly var movement = ref registry.GetComponent<FlyweightMovementConfig>(record, MovementId);

			registry.Publish(new IntrinsicDefinitionId("Unit.Static.Decal"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(TagId, "Decal")
			});

			Assert.AreEqual(4f, movement.Speed, "Reads stay valid until the component's table changes");

			ref readonly var fresh = ref registry.GetComponent<FlyweightMovementConfig>(record, MovementId);
			Assert.AreEqual(fresh.Speed, movement.Speed);
		}

		[Test]
		public void RT22_PublishRevision_AfterSlotReuse_Throws()
		{
			var record = registry.Publish(grunt, MovementEntry(1f));

			Assert.IsTrue(registry.TryRetire(record));

			var reused = registry.Publish(
				new IntrinsicDefinitionId("Unit.Orc.Warlord"), MovementEntry(9f));

			Assert.AreEqual(record.Slot, reused.Slot, "The retired slot must be reused");

			Assert.Throws<InvalidOperationException>(
				() => registry.PublishRevision(grunt, MovementEntry(2f)),
				"A retired-latest lineage whose slot was reused must not resurrect");

			Assert.IsFalse(registry.TryResolve(grunt, 2, out _));
			Assert.IsTrue(registry.TryResolve(reused, out _));
		}

		private static List<IntrinsicComponentEntry> MovementEntry(float speed)
		{
			return new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = speed })
			};
		}

		private static class StructComparers
		{
			public static bool AreEqual(byte[] left, byte[] right)
			{
				if (left.Length != right.Length)
					return false;

				for (int i = 0; i < left.Length; i++)
				{
					if (left[i] != right[i])
						return false;
				}

				return true;
			}
		}
	}
}