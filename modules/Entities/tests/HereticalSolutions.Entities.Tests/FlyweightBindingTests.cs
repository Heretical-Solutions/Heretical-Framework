using System;

using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// An ordinary local component outside the intrinsic schema: it must behave
	/// as an ordinary component and survive every flyweight operation.
	/// </summary>
	public struct FlyweightLocalMarker
	{
		public int Value;
	}

	/// <summary>
	/// Binding lifecycle behaviour (BD1–BD13): one binding per logical entity in
	/// its primary owning domain, unbound/valid/invalid binding states, binding
	/// rejection contracts, record retention through the registry lease
	/// mechanism, retention swap on rebind, reconciliation of destroyed-entity
	/// bindings, generation reuse without stale-binding aliasing, ordinary local
	/// component preservation, one binding type across bound archetypes, spawn
	/// recipe registration/reset, and unregistered-type read rejection.
	/// </summary>
	public class FlyweightBindingTests
	{
		private const uint MovementId = 1;

		private const uint TagId = 2;

		private const uint EnumTagId = 3;

		private const string Domain = "FlyweightBindingDomain";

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

		private IntrinsicRef PublishGrunt(float speed, int footwear = 1)
		{
			return registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = speed, Footwear = footwear }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			});
		}

		private IntrinsicRef PublishGruntRevision(float speed, int footwear = 1)
		{
			return registry.PublishRevision(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = speed, Footwear = footwear }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			});
		}

		#region Binding lifecycle

		[Test]
		public void BD1_Bind_ValidState_PinsExactRecord()
		{
			var record = PublishGrunt(5.5f, 2);
			var entity = Spawn();

			Assert.AreEqual(EFlyweightBindingState.Unbound, access.GetBindingState(entity));
			Assert.IsTrue(access.TryBind(entity, record));
			Assert.AreEqual(EFlyweightBindingState.Valid, access.GetBindingState(entity));

			Assert.IsTrue(access.TryInspect(entity, out var inspection));
			Assert.AreEqual(EFlyweightBindingState.Valid, inspection.BindingState);
			Assert.AreEqual(record, inspection.Record);
			Assert.AreEqual(1u, inspection.BindingVersion);
			Assert.AreEqual(1u, inspection.RecordRevision);
		}

		[Test]
		public void BD2_UnboundEntity_ReportsOrdinaryLocalSemantics()
		{
			var record = PublishGrunt(5.5f, 2);
			var entity = Spawn();

			// Unbound with no local value: reported as None with the Unbound state.
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var absent));
			Assert.AreEqual(EFlyweightEffectiveSource.None, absent.Source);
			Assert.AreEqual(EFlyweightBindingState.Unbound, absent.BindingState);

			// Unbound with a local value: the local is reported, not silently dropped.
			Descriptor(entity).TryAddComponent(new FlyweightMovementConfig { Speed = 3f, Footwear = 1 });

			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var local));
			Assert.AreEqual(EFlyweightEffectiveSource.LocalOnly, local.Source);
			Assert.AreEqual(3f, local.Value.Speed);
			Assert.AreEqual(EFlyweightBindingState.Unbound, local.BindingState);

			// Binding then resolves the record; the ordinary local becomes a deviation.
			Assert.IsTrue(access.TryBind(entity, record));
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var bound));
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, bound.Source);
			Assert.AreEqual(EFlyweightBindingState.Valid, bound.BindingState);
		}

		[Test]
		public void BD3_DoubleBind_Rejected()
		{
			var first = PublishGrunt(5.5f, 2);
			var second = PublishGruntRevision(7f, 3);
			var entity = Spawn();

			Assert.IsTrue(access.TryBind(entity, first));
			Assert.IsFalse(access.TryBind(entity, second));

			Assert.AreEqual(EFlyweightBindingState.Valid, access.GetBindingState(entity));
			Assert.IsTrue(access.TryInspect(entity, out var inspection));
			Assert.AreEqual(first, inspection.Record);
			Assert.AreEqual(1u, inspection.BindingVersion);
		}

		[Test]
		public void BD4_Bind_RejectsForeignDomainUnresolvedAndRetiredRecords()
		{
			var record = PublishGrunt(5.5f, 2);
			var entity = Spawn();

			// Unresolved reference.
			Assert.IsFalse(access.TryBind(entity, IntrinsicRef.None));

			// Foreign domain: a second registry's record never binds here.
			var foreign = new IntrinsicRegistry();
			foreign.RegisterComponent<FlyweightMovementConfig>(MovementId, "OtherDomain");
			var foreignRecord = foreign.Publish(
				new IntrinsicDefinitionId("Unit.Other"),
				new List<IntrinsicComponentEntry>
				{
					new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 1f })
				});
			Assert.IsFalse(access.TryBind(entity, foreignRecord));

			// Retired record (no lease yet, so retirement succeeds).
			var retired = PublishGruntRevision(6f, 2);
			Assert.IsTrue(registry.TryRetire(retired));
			Assert.IsFalse(access.TryBind(entity, retired));

			// The valid record still binds afterwards.
			Assert.IsTrue(access.TryBind(entity, record));
		}

		[Test]
		public void BD5_InvalidBinding_ReportedNotSilentlyAbsent()
		{
			var retired = PublishGrunt(5.5f, 2);
			Assert.IsTrue(registry.TryRetire(retired));

			var entity = Spawn();

			// A natively attached binding pinning a retired record is an
			// invalid/pending binding, not an unbound entity.
			manager.World.Add<FlyweightBinding>(Descriptor(entity).Entity, new FlyweightBinding(retired, 1, 0UL, null));

			Assert.AreEqual(EFlyweightBindingState.Invalid, access.GetBindingState(entity));

			// Reads report the invalid state instead of silently treating every
			// intrinsic component as absent.
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var result));
			Assert.AreEqual(EFlyweightBindingState.Invalid, result.BindingState);
			Assert.AreEqual(EFlyweightEffectiveSource.None, result.Source);

			Assert.Throws<InvalidOperationException>(
				() => access.ReadEffectiveReadonly<FlyweightMovementConfig>(entity));

			// An existing local value is still reported through the invalid state.
			Descriptor(entity).TryAddComponent(new FlyweightMovementConfig { Speed = 3f, Footwear = 1 });

			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var withLocal));
			Assert.AreEqual(EFlyweightBindingState.Invalid, withLocal.BindingState);
			Assert.AreEqual(EFlyweightEffectiveSource.LocalOnly, withLocal.Source);
			Assert.AreEqual(3f, withLocal.Value.Speed);

			// Hot read returns the real local reference even under the invalid state.
			ref readonly var local = ref access.ReadEffectiveReadonly<FlyweightMovementConfig>(entity);
			Assert.AreEqual(3f, local.Speed);

			// Write operations refuse the invalid binding.
			Assert.IsFalse(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }));

			// The destructive unbind removes the invalid binding without records.
			tracker.DrainChanges();
			Assert.IsTrue(access.UnbindAndDropDefaults(entity));
			Assert.AreEqual(EFlyweightBindingState.Unbound, access.GetBindingState(entity));
			Assert.AreEqual(0, tracker.PendingChangeCount);
		}

		[Test]
		public void BD6_BindingAcquiresRetentionLease_UnbindReleases()
		{
			var record = PublishGrunt(5.5f, 2);
			var entity = Spawn();

			// The binding acquires a retention lease: retirement is refused.
			Assert.IsTrue(access.TryBind(entity, record));
			Assert.IsFalse(registry.TryRetire(record));

			// The destructive unbind releases it.
			Assert.IsTrue(access.UnbindAndDropDefaults(entity));
			Assert.IsTrue(registry.TryRetire(record));
		}

		[Test]
		public void BD7_MaterializeAndUnbind_ReleasesRetentionLease()
		{
			var record = PublishGrunt(5.5f, 2);
			var entity = Spawn();

			Assert.IsTrue(access.TryBind(entity, record));
			Assert.IsFalse(registry.TryRetire(record));

			Assert.IsTrue(access.MaterializeAndUnbind(entity));
			Assert.IsTrue(registry.TryRetire(record));
		}

		[Test]
		public void BD8_Rebind_SwapsRetention_OldRecordRetirementEligibleOnlyWhenUnreferenced()
		{
			var first = PublishGrunt(5.5f, 2);
			var second = PublishGruntRevision(7f, 3);

			var a = Spawn();
			var b = Spawn();

			Assert.IsTrue(access.TryBind(a, first));
			Assert.IsTrue(access.TryBind(b, first));

			Assert.IsTrue(access.RebindAndReset(a, second));

			// The first record is still retained by b's binding; the second is
			// now retained by a's binding.
			Assert.IsFalse(registry.TryRetire(first));
			Assert.IsFalse(registry.TryRetire(second));

			Assert.IsTrue(access.UnbindAndDropDefaults(a));
			Assert.IsTrue(registry.TryRetire(second));
			Assert.IsFalse(registry.TryRetire(first));

			Assert.IsTrue(access.UnbindAndDropDefaults(b));
			Assert.IsTrue(registry.TryRetire(first));
		}

		[Test]
		public void BD9_ReconcileBindings_ReleasesLeasesOfDestroyedEntities()
		{
			var record = PublishGrunt(5.5f, 2);
			var entity = Spawn();

			Assert.IsTrue(access.TryBind(entity, record));
			Assert.IsTrue(manager.TryDespawn(entity));

			// The destroyed entity's binding component is gone, but the surface's
			// tracked lease keeps the record retained until reconciliation.
			Assert.IsFalse(registry.TryRetire(record));

			Assert.AreEqual(1, access.ReconcileBindings());
			Assert.IsTrue(registry.TryRetire(record));

			// Reconciliation is idempotent.
			Assert.AreEqual(0, access.ReconcileBindings());
		}

		[Test]
		public void BD10_GenerationReuse_RecycledSlotDoesNotAliasStaleBinding()
		{
			var record = PublishGrunt(5.5f, 2);

			var first = Spawn();
			Assert.IsTrue(access.TryBind(first, record));
			Assert.IsTrue(manager.TryDespawn(first));

			// The destroyed entity's binding lease is released at reconciliation,
			// so its record becomes retirement-eligible.
			Assert.AreEqual(1, access.ReconcileBindings());

			// A recycled slot starts unbound: no stale binding alias.
			var second = Spawn();
			Assert.AreEqual(EFlyweightBindingState.Unbound, access.GetBindingState(second));
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(second, out var result));
			Assert.AreEqual(EFlyweightBindingState.Unbound, result.BindingState);
			// The dead reference no longer resolves.
			Assert.IsFalse(manager.TryGetEntity(first, out _));

			// Record-slot generation reuse: a retired reference never resolves,
			// and a natively attached stale binding reports the invalid state.
			Assert.IsTrue(registry.TryRetire(record));
			var peon = registry.Publish(
				new IntrinsicDefinitionId("Unit.Orc.Peon"),
				new List<IntrinsicComponentEntry>
				{
					new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 4f, Footwear = 1 })
				});

			Assert.IsFalse(registry.TryResolve(record, out _));
			Assert.IsTrue(registry.TryResolve(peon, out _));

			manager.World.Add<FlyweightBinding>(Descriptor(second).Entity, new FlyweightBinding(record, 1, 0UL, null));
			Assert.AreEqual(EFlyweightBindingState.Invalid, access.GetBindingState(second));
		}

		[Test]
		public void BD11_OrdinaryLocalComponents_UnchangedByFlyweightOperations()
		{
			var record = PublishGrunt(5.5f, 2);
			var entity = Spawn();

			Assert.IsTrue(access.TryBind(entity, record));

			// An ordinary local component outside the intrinsic schema.
			Descriptor(entity).TryAddComponent(new FlyweightLocalMarker { Value = 7 });
			Assert.IsTrue(Descriptor(entity).HasComponent<FlyweightLocalMarker>());

			// It is untouched by deviation writes, reversion, and rebind.
			Assert.IsTrue(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }));
			Assert.IsTrue(access.RevertAllDeviations(entity));
			Assert.IsTrue(Descriptor(entity).HasComponent<FlyweightLocalMarker>());

			Assert.IsTrue(access.RebindAndReset(entity, PublishGruntRevision(7f, 3)));
			Assert.IsTrue(Descriptor(entity).HasComponent<FlyweightLocalMarker>());

			Assert.IsTrue(access.MaterializeAndUnbind(entity));
			Assert.IsTrue(Descriptor(entity).HasComponent<FlyweightLocalMarker>());

			// And it is not an intrinsic-capable component for the surface.
			Assert.Throws<ArgumentException>(
				() => access.TryResolveEffective<FlyweightLocalMarker>(entity, out _));
		}

		[Test]
		public void BD12_OneBindingType_PresentInEveryBoundArchetype()
		{
			var first = PublishGrunt(5.5f, 2);
			var second = PublishGruntRevision(7f, 3);

			var a = Spawn();
			var b = Spawn();

			Assert.IsTrue(access.TryBind(a, first));
			Assert.IsTrue(access.TryBind(b, second));

			// The same binding component type is present in both archetypes even
			// though the bound records differ and only one carries a deviation.
			Assert.IsTrue(Descriptor(a).HasComponent<FlyweightBinding>());
			Assert.IsTrue(Descriptor(b).HasComponent<FlyweightBinding>());

			Assert.IsTrue(access.SetEffective(a, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }));

			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(a, out var aResult));
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(b, out var bResult));

			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, aResult.Source);
			Assert.AreEqual(9f, aResult.Value.Speed);
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, bResult.Source);
			Assert.AreEqual(7f, bResult.Value.Speed);
		}

		[Test]
		public void BD13_SpawnRecipe_RegisterValidateAndReset()
		{
			var record = PublishGrunt(5.5f, 2);

			var recipe = new FlyweightSpawnRecipe(
				record,
				new[]
				{
					new KeyValuePair<Type, object>(
						typeof(FlyweightMovementConfig),
						new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }),
					new KeyValuePair<Type, object>(
						typeof(FlyweightNamedTag),
						new FlyweightNamedTag { Name = "Override" })
				},
				new[] { typeof(FlyweightEnumTag) });

			// Invalid recipes are rejected: duplicate component types, and an
			// initially suppressed type the recipe's record does not supply.
			Assert.IsFalse(access.TryRegisterSpawnRecipe(Spawn(), new FlyweightSpawnRecipe(
				record,
				new[]
				{
					new KeyValuePair<Type, object>(typeof(FlyweightMovementConfig), new FlyweightMovementConfig { Speed = 1f }),
					new KeyValuePair<Type, object>(typeof(FlyweightMovementConfig), new FlyweightMovementConfig { Speed = 2f })
				},
				null)));

			var peonRecord = registry.Publish(
				new IntrinsicDefinitionId("Unit.Orc.Peon"),
				new List<IntrinsicComponentEntry>
				{
					new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 4f, Footwear = 1 })
				});

			Assert.IsFalse(access.TryRegisterSpawnRecipe(Spawn(), new FlyweightSpawnRecipe(
				peonRecord,
				null,
				new[] { typeof(FlyweightEnumTag) })));

			// A valid recipe binds and resets through the surface.
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record, recipe));

			// Mutate away from the recipe state.
			Assert.IsTrue(access.SetEffective(entity, new FlyweightMovementConfig { Speed = 1f, Footwear = 9 }));
			Assert.IsTrue(access.RemoveEffective<FlyweightNamedTag>(entity));

			tracker.DrainChanges();

			// Reset re-applies the recipe: Movement override, Tag override, EnumTag suppressed.
			Assert.IsTrue(access.ResetToPrototype(entity));

			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var movement));
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, movement.Source);
			Assert.AreEqual(9f, movement.Value.Speed);
			Assert.AreEqual(1, movement.Value.Footwear);

			Assert.IsTrue(access.TryResolveEffective<FlyweightNamedTag>(entity, out var tag));
			Assert.AreEqual(EFlyweightEffectiveSource.Deviation, tag.Source);
			Assert.AreEqual("Override", tag.Value.Name);

			Assert.IsTrue(access.TryResolveEffective<FlyweightEnumTag>(entity, out var enumTag));
			Assert.AreEqual(EFlyweightEffectiveSource.Suppressed, enumTag.Source);

			// The reset emitted effective differences.
			Assert.Greater(tracker.PendingChangeCount, 0);
		}

		[Test]
		public void BD14_UnregisteredComponentType_ReadsAndWritesReject()
		{
			var record = PublishGrunt(5.5f, 2);
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, record));

			Assert.Throws<ArgumentException>(
				() => access.TryResolveEffective<FlyweightLocalMarker>(entity, out _));

			Assert.Throws<ArgumentException>(
				() => access.SetEffective(entity, new FlyweightLocalMarker { Value = 1 }));

			Assert.Throws<ArgumentException>(
				() => access.ReadEffectiveReadonly<FlyweightLocalMarker>(entity));
		}

		#endregion
	}
}