using System;

using System.Collections.Generic;

using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Effective change-record behaviour (CR1–CR12): the logical before/after
	/// effective changes the flyweight surface reports to the change tracker,
	/// distinct from the misleading physical component events. The first
	/// override of an inherited value is a component change, never a component
	/// add; removal into suppression and destructive unbind are component
	/// removals; reverting a suppression to an inherited value is a component
	/// add; reverting an override is a component change; rebind and reset emit
	/// the effective differences; materialize emits nothing because the
	/// effective state is preserved.
	/// </summary>
	public class FlyweightChangeRecordTests
	{
		private const uint MovementId = 1;

		private const uint TagId = 2;

		private const uint EnumTagId = 3;

		private const string Domain = "FlyweightChangeRecordDomain";

		private IntrinsicRegistry registry;

		private ArchECSEntityManager manager;

		private EntityChangeTracker tracker;

		private FlyweightEntityAccess access;

		private IntrinsicDefinitionId grunt;

		[SetUp]
		public void SetUp()
		{
			registry = new IntrinsicRegistry();
			registry.RegisterComponent<FlyweightMovementConfig>(MovementId, Domain);
			registry.RegisterComponent<FlyweightNamedTag>(TagId, Domain);
			registry.RegisterComponent<FlyweightEnumTag>(EnumTagId, Domain);

			grunt = new IntrinsicDefinitionId("Unit.Orc.Grunt");

			manager = new ArchECSEntityManager(worldId: 0);
			tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);
			access = new FlyweightEntityAccess(
				registry,
				manager,
				Domain,
				(entity, componentType, kind) => tracker.RecordEffectiveComponentChange(entity, componentType, kind));
		}

		[TearDown]
		public void TearDown()
		{
			manager.Dispose();
		}

		private EntityRef Spawn()
		{
			Assert.IsTrue(manager.TrySpawn(new SpawnRequest(), out var descriptor, out var error), $"Spawn failed: {error}");
			return descriptor.Ref;
		}

		private ArchECSEntityDescriptor Descriptor(EntityRef entity)
		{
			Assert.IsTrue(manager.TryGetEntity(entity, out var descriptor));
			return (ArchECSEntityDescriptor)descriptor;
		}

		private List<IntrinsicComponentEntry> FullEntries(float speed, float footwear)
		{
			return new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = speed, Footwear = (int)footwear }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			};
		}

		private List<IntrinsicComponentEntry> WithoutMovementEntries()
		{
			return new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			};
		}

		private List<string> DrainChanges()
		{
			var changes = new List<string>();

			foreach (var record in tracker.DrainChanges())
				changes.Add(record.ComponentType.Name + ":" + record.Kind);

			changes.Sort();
			return changes;
		}

		[Test]
		public void CR1_FirstOverrideOfInheritedValue_ComponentChangedNotAdded()
		{
			var record = registry.Publish(grunt, FullEntries(5f, 2f));
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));
			tracker.DrainChanges();

			Assert.IsTrue(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }));

			// The physical operation was an Arch add, but the logical effective
			// change is a component change: an inherited value became an override.
			CollectionAssert.AreEqual(new[] { "FlyweightMovementConfig:ComponentChanged" }, DrainChanges());
		}

		[Test]
		public void CR2_RemoveEffectiveIntoSuppression_ComponentRemoved()
		{
			var record = registry.Publish(grunt, FullEntries(5f, 2f));
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));

			// An intrinsic-only value removed into suppression.
			tracker.DrainChanges();
			Assert.IsTrue(access.RemoveEffective<FlyweightMovementConfig>(entity));
			CollectionAssert.AreEqual(new[] { "FlyweightMovementConfig:ComponentRemoved" }, DrainChanges());

			// An override removed into suppression.
			Assert.IsTrue(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }));
			tracker.DrainChanges();
			Assert.IsTrue(access.RemoveEffective<FlyweightMovementConfig>(entity));
			CollectionAssert.AreEqual(new[] { "FlyweightMovementConfig:ComponentRemoved" }, DrainChanges());
		}

		[Test]
		public void CR3_RevertSuppressionToInheritedValue_ComponentAdded()
		{
			var record = registry.Publish(grunt, FullEntries(5f, 2f));
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));

			Assert.IsTrue(access.RemoveEffective<FlyweightMovementConfig>(entity));
			tracker.DrainChanges();

			Assert.IsTrue(access.Revert<FlyweightMovementConfig>(entity));

			// The suppressed component becomes effective again: a component add.
			CollectionAssert.AreEqual(new[] { "FlyweightMovementConfig:ComponentAdded" }, DrainChanges());
		}

		[Test]
		public void CR4_RevertOverrideToIntrinsicDefault_ComponentChanged()
		{
			var record = registry.Publish(grunt, FullEntries(5f, 2f));
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));

			Assert.IsTrue(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }));
			tracker.DrainChanges();

			Assert.IsTrue(access.Revert<FlyweightMovementConfig>(entity));

			// The override returns to its intrinsic default: a component change.
			CollectionAssert.AreEqual(new[] { "FlyweightMovementConfig:ComponentChanged" }, DrainChanges());
		}

		[Test]
		public void CR5_RebindAndReset_EmitsEffectiveDiff()
		{
			var first = registry.Publish(grunt, FullEntries(5f, 2f));
			var second = registry.PublishRevision(grunt, FullEntries(7f, 3f));
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, first));

			// Movement deviation; Tag suppressed; EnumTag intrinsic.
			Assert.IsTrue(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }));
			Assert.IsTrue(access.RemoveEffective<FlyweightNamedTag>(entity));
			tracker.DrainChanges();

			Assert.IsTrue(access.RebindAndReset(entity, second));

			var changes = DrainChanges();

			// Movement: deviation(9,1) -> intrinsic(7,3): ComponentChanged.
			// Tag: suppressed -> intrinsic("Grunt"): ComponentAdded.
			// EnumTag: intrinsic(Common) -> intrinsic(Common): no change.
			CollectionAssert.AreEqual(
				new[] { "FlyweightMovementConfig:ComponentChanged", "FlyweightNamedTag:ComponentAdded" },
				changes);
		}

		[Test]
		public void CR6_MaterializeAndUnbind_EmitsNoEffectiveChangeRecords()
		{
			var record = registry.Publish(grunt, FullEntries(5f, 2f));
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));
			Assert.IsTrue(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }));
			tracker.DrainChanges();

			Assert.IsTrue(access.MaterializeAndUnbind(entity));

			// The effective state is preserved exactly, so nothing is reported.
			Assert.AreEqual(0, tracker.PendingChangeCount);
			CollectionAssert.IsEmpty(DrainChanges());
		}

		[Test]
		public void CR7_SetEffectiveAfterSuppression_ComponentAdded()
		{
			var record = registry.Publish(grunt, FullEntries(5f, 2f));
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));

			Assert.IsTrue(access.RemoveEffective<FlyweightMovementConfig>(entity));
			tracker.DrainChanges();

			Assert.IsTrue(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }));

			// Absent (suppressed) -> present (deviation): a component add.
			CollectionAssert.AreEqual(new[] { "FlyweightMovementConfig:ComponentAdded" }, DrainChanges());
		}

		[Test]
		public void CR8_GetWritableInherited_ComponentChanged_Suppressed_ComponentAdded()
		{
			var record = registry.Publish(grunt, FullEntries(5f, 2f));

			// GetWritable on an inherited value: Intrinsic -> Deviation, changed.
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));
			tracker.DrainChanges();

			ref var inherited = ref access.GetWritable<FlyweightMovementConfig>(entity);
			Assert.AreEqual(5f, inherited.Speed);
			CollectionAssert.AreEqual(new[] { "FlyweightMovementConfig:ComponentChanged" }, DrainChanges());

			// GetWritable on a suppressed value: Suppressed -> Deviation, added.
			var suppressedEntity = Spawn();
			Assert.IsTrue(access.TryBind(suppressedEntity, record));
			Assert.IsTrue(access.RemoveEffective<FlyweightMovementConfig>(suppressedEntity));
			tracker.DrainChanges();

			ref var materialized = ref access.GetWritable<FlyweightMovementConfig>(suppressedEntity);
			Assert.AreEqual(5f, materialized.Speed);
			CollectionAssert.AreEqual(new[] { "FlyweightMovementConfig:ComponentAdded" }, DrainChanges());
		}

		[Test]
		public void CR9_ResetToPrototype_EmitsEffectiveDiff()
		{
			var record = registry.Publish(grunt, FullEntries(5f, 2f));
			var recipe = new FlyweightSpawnRecipe(
				record,
				new[]
				{
					new KeyValuePair<Type, object>(
						typeof(FlyweightMovementConfig),
						new FlyweightMovementConfig { Speed = 9f, Footwear = 1 })
				},
				new[] { typeof(FlyweightNamedTag) });

			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record, recipe));
			tracker.DrainChanges();

			Assert.IsTrue(access.ResetToPrototype(entity));

			var changes = DrainChanges();

			// Movement: intrinsic(5,2) -> deviation(9,1): ComponentChanged.
			// Tag: intrinsic("Grunt") -> suppressed: ComponentRemoved.
			// EnumTag: intrinsic(Common) -> intrinsic(Common): no change.
			CollectionAssert.AreEqual(
				new[] { "FlyweightMovementConfig:ComponentChanged", "FlyweightNamedTag:ComponentRemoved" },
				changes);
		}

		[Test]
		public void CR10_UnbindAndDropDefaults_RemovesInheritedValues_InvalidBindingNoRecords()
		{
			var record = registry.Publish(grunt, FullEntries(5f, 2f));
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));
			tracker.DrainChanges();

			// A valid binding drops every inherited value: one removal each.
			Assert.IsTrue(access.UnbindAndDropDefaults(entity));
			CollectionAssert.AreEqual(
				new[]
				{
					"FlyweightEnumTag:ComponentRemoved",
					"FlyweightMovementConfig:ComponentRemoved",
					"FlyweightNamedTag:ComponentRemoved"
				},
				DrainChanges());

			// An invalid binding is removed without records: its effective state
			// cannot be resolved.
			var retired = registry.PublishRevision(grunt, FullEntries(6f, 2f));
			Assert.IsTrue(registry.TryRetire(retired));

			var invalidEntity = Spawn();
			manager.World.Add<FlyweightBinding>(
				Descriptor(invalidEntity).Entity,
				new FlyweightBinding(retired, 1, 0UL, null));

			tracker.DrainChanges();
			Assert.IsTrue(access.UnbindAndDropDefaults(invalidEntity));
			Assert.AreEqual(0, tracker.PendingChangeCount);
		}

		[Test]
		public void CR11_RemoveEffectiveLocalOnly_NoTombstone_Idempotent()
		{
			// A record without Movement: Movement is a local-only component.
			var record = registry.Publish(grunt, WithoutMovementEntries());
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));

			Assert.IsTrue(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }));
			tracker.DrainChanges();

			// The local-only value is removed without a tombstone.
			Assert.IsTrue(access.RemoveEffective<FlyweightMovementConfig>(entity));
			CollectionAssert.AreEqual(new[] { "FlyweightMovementConfig:ComponentRemoved" }, DrainChanges());

			// The component is absent, not suppressed.
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var result));
			Assert.AreEqual(EFlyweightEffectiveSource.None, result.Source);
			Assert.IsFalse(result.IsInconsistentNativeState);

			// Removing again is idempotent and reports nothing.
			Assert.IsTrue(access.RemoveEffective<FlyweightMovementConfig>(entity));
			Assert.AreEqual(0, tracker.PendingChangeCount);
		}

		[Test]
		public void CR12_RevertAllDeviations_MixedKinds_PreservesBindingAndOrdinaries()
		{
			var record = registry.Publish(grunt, FullEntries(5f, 2f));
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));

			// Movement override -> changed; Tag suppressed -> added; EnumTag
			// intrinsic (untouched); an ordinary local extra is preserved.
			Assert.IsTrue(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }));
			Assert.IsTrue(access.RemoveEffective<FlyweightNamedTag>(entity));
			Descriptor(entity).TryAddComponent(new FlyweightLocalMarker { Value = 7 });

			tracker.DrainChanges();

			Assert.IsTrue(access.RevertAllDeviations(entity));

			CollectionAssert.AreEqual(
				new[] { "FlyweightMovementConfig:ComponentChanged", "FlyweightNamedTag:ComponentAdded" },
				DrainChanges());

			// The binding and the ordinary local component are preserved.
			Assert.AreEqual(EFlyweightBindingState.Valid, access.GetBindingState(entity));
			Assert.IsTrue(Descriptor(entity).HasComponent<FlyweightLocalMarker>());

			// Every intrinsic-capable component is back to its intrinsic value.
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var movement));
			Assert.IsTrue(access.TryResolveEffective<FlyweightNamedTag>(entity, out var tag));
			Assert.IsTrue(access.TryResolveEffective<FlyweightEnumTag>(entity, out var enumTag));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, movement.Source);
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, tag.Source);
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, enumTag.Source);
		}
	}
}