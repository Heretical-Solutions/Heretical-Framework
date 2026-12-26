using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Flyweight-aware universe snapshot capture and restore at the universe
	/// level: the full-state round-trip proven against the flattened
	/// effective-state oracle, the honest validation failures (missing record,
	/// content-hash mismatch) that write nothing, stale-reference and
	/// different-generation adversarial cases, retention-lease prevention and
	/// reconstruction, semantic snapshot equality, the quiescent capture
	/// barrier, double-restore idempotency, and the empty (pre-flyweight)
	/// path.
	/// </summary>
	public class FlyweightUniverseSnapshotTests
	{
		private const int UniverseId = 7;

		private const int DomainId = 1;

		private const uint MovementId = 1;

		private const uint TagId = 2;

		private const uint EnumTagId = 3;

		private const uint LoadoutId = 4;

		private const string ComponentDomain = "FlyweightUniverseDomain";

		private EntityUniverse universe;

		private ArchECSEntityManager manager;

		private EntityChangeTracker tracker;

		private IntrinsicRegistry registry;

		private FlyweightEntityAccess access;

		private UniverseSnapshotStore store;

		private IntrinsicDefinitionId grunt;

		private IntrinsicDefinitionId elite;

		private IntrinsicDefinitionId loadout;

		[SetUp]
		public void SetUp()
		{
			registry = new IntrinsicRegistry();
			registry.RegisterComponent<FlyweightMovementConfig>(MovementId, ComponentDomain);
			registry.RegisterComponent<FlyweightNamedTag>(TagId, ComponentDomain);
			registry.RegisterComponent<FlyweightEnumTag>(EnumTagId, ComponentDomain);
			registry.RegisterComponent<FlyweightLoadout>(LoadoutId, ComponentDomain, new CopyingLoadoutPolicy());

			grunt = new IntrinsicDefinitionId("Unit.Orc.Grunt");
			elite = new IntrinsicDefinitionId("Unit.Orc.Elite");
			loadout = new IntrinsicDefinitionId("Item.Loadout.Basic");

			manager = new ArchECSEntityManager(worldId: 0);
			tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);
			access = new FlyweightEntityAccess(
				registry,
				manager,
				ComponentDomain,
				(entity, componentType, kind) => tracker.RecordEffectiveComponentChange(entity, componentType, kind));

			universe = new EntityUniverse(UniverseId);
			universe.TryRegisterDomain(DomainId, manager);
			universe.TryRegisterComponentOwnership(typeof(FlyweightMovementConfig), DomainId);
			universe.TryRegisterComponentOwnership(typeof(FlyweightNamedTag), DomainId);
			universe.TryRegisterComponentOwnership(typeof(FlyweightEnumTag), DomainId);
			universe.TryRegisterComponentOwnership(typeof(FlyweightBinding), DomainId);
			universe.TryRegisterComponentOwnership(typeof(FlyweightLocalMarker), DomainId);

			store = new UniverseSnapshotStore(universe);
			store.AttachFlyweightRegistry(registry);
			store.AttachFlyweightBindingSource(DomainId, access);
		}

		[TearDown]
		public void TearDown()
		{
			manager.Dispose();
			universe.Dispose();
		}

		private EntityRef SpawnCanonical()
		{
			Assert.IsTrue(universe.TrySpawnCanonical(new SpawnRequest(), DomainId, out var canonical, out var error),
				$"Canonical spawn failed: {error}");
			Assert.IsTrue(universe.TryResolveLive(canonical, DomainId, out var descriptor));
			return ((ArchECSEntityDescriptor)descriptor).Ref;
		}

		private ArchECSEntityDescriptor Descriptor(EntityRef entity)
		{
			Assert.IsTrue(manager.TryGetEntity(entity, out var descriptor));
			return (ArchECSEntityDescriptor)descriptor;
		}

		private IntrinsicRef PublishGrunt(float speed = 5.5f, int footwear = 2)
		{
			return registry.Publish(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = speed, Footwear = footwear }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			});
		}

		private IntrinsicRef PublishElite()
		{
			return registry.Publish(elite, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 9f, Footwear = 1 }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Elite" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Rare })
			});
		}

		private IntrinsicRef PublishLoadout(params string[] items)
		{
			var payload = new FlyweightLoadout();
			payload.Items.AddRange(items);

			return registry.Publish(loadout, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(LoadoutId, payload)
			});
		}

		private uint InspectVersion(EntityRef entity)
		{
			Assert.IsTrue(access.TryInspect(entity, out var inspection));
			return inspection.BindingVersion;
		}

		private void SuppressNative(EntityRef entity, int ordinal)
		{
			var descriptor = Descriptor(entity);
			Assert.IsTrue(descriptor.TryGetComponent<FlyweightBinding>(out var binding));
			Assert.IsTrue(descriptor.TryReplaceComponent(new FlyweightBinding(
				binding.Record,
				binding.Version + 1u,
				binding.SuppressionMask | (1UL << ordinal),
				binding.SuppressionSpill)));
		}

		private static void AssertEffectiveMatches(
			FlyweightFlattenedOracle oracle,
			FlyweightEntityAccess access,
			EntityRef entity)
		{
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity, out var movement));
			Assert.AreEqual(oracle.ResolveSource(typeof(FlyweightMovementConfig)), movement.Source);
			Assert.AreEqual(oracle.IsInconsistent(typeof(FlyweightMovementConfig)), movement.IsInconsistentNativeState);

			if (movement.Source == EFlyweightEffectiveSource.None || movement.Source == EFlyweightEffectiveSource.Suppressed)
				Assert.IsNull(oracle.ResolveValue(typeof(FlyweightMovementConfig)));
			else
				Assert.AreEqual((FlyweightMovementConfig)oracle.ResolveValue(typeof(FlyweightMovementConfig)), movement.Value);

			Assert.IsTrue(access.TryResolveEffective<FlyweightEnumTag>(entity, out var enumTag));
			Assert.AreEqual(oracle.ResolveSource(typeof(FlyweightEnumTag)), enumTag.Source);

			if (enumTag.Source == EFlyweightEffectiveSource.None || enumTag.Source == EFlyweightEffectiveSource.Suppressed)
				Assert.IsNull(oracle.ResolveValue(typeof(FlyweightEnumTag)));
			else
				Assert.AreEqual((FlyweightEnumTag)oracle.ResolveValue(typeof(FlyweightEnumTag)), enumTag.Value);

			Assert.IsTrue(access.TryResolveEffective<FlyweightNamedTag>(entity, out var tag));
			Assert.AreEqual(oracle.ResolveSource(typeof(FlyweightNamedTag)), tag.Source);

			if (tag.Source == EFlyweightEffectiveSource.None || tag.Source == EFlyweightEffectiveSource.Suppressed)
				Assert.IsNull(oracle.ResolveValue(typeof(FlyweightNamedTag)));
			else
				Assert.AreEqual((FlyweightNamedTag)oracle.ResolveValue(typeof(FlyweightNamedTag)), tag.Value);
		}

		#region Round-trip

		[Test]
		public void US1_RoundTrip_FullFlyweightState_RestoresEffectiveEquality()
		{
			var gruntRef = PublishGrunt();
			var eliteRef = PublishElite();
			var loadoutRef = PublishLoadout("bandage", "rations");

			// entity1: bound with a movement deviation.
			var entity1 = SpawnCanonical();
			Assert.IsTrue(access.TryBind(entity1, gruntRef));
			Assert.IsTrue(access.SetEffective(entity1, new FlyweightMovementConfig { Speed = 7f, Footwear = 2 }));

			// entity2: bound with an initially suppressed component (recipe).
			// TryBind registers the recipe; ResetToPrototype applies it
			// (including InitiallySuppressed).
			var entity2 = SpawnCanonical();
			var recipe = new FlyweightSpawnRecipe(
				gruntRef,
				new List<KeyValuePair<Type, object>>(),
				new List<Type> { typeof(FlyweightEnumTag) });
			Assert.IsTrue(access.TryBind(entity2, gruntRef, recipe));
			Assert.IsTrue(access.ResetToPrototype(entity2));

			// entity3: unbound with ordinary local state only.
			var entity3 = SpawnCanonical();
			Assert.IsTrue(Descriptor(entity3).TryAddComponent(new FlyweightLocalMarker { Value = 42 }));

			// The oracle mirrors the pre-capture state (post-capture mutations
			// are not mirrored: the oracle is the expected post-restore state).
			var oracle1 = new FlyweightFlattenedOracle(registry);
			oracle1.Bind(gruntRef);
			oracle1.SetEffective(typeof(FlyweightMovementConfig), new FlyweightMovementConfig { Speed = 7f, Footwear = 2 });

			var oracle2 = new FlyweightFlattenedOracle(registry);
			oracle2.Bind(gruntRef);
			oracle2.RawSetSuppressed(typeof(FlyweightEnumTag), true);

			var version1 = InspectVersion(entity1);
			var version2 = InspectVersion(entity2);

			store.Capture(10);
			Assert.IsTrue(store.TryGet(10, out var captured));

			// Post-capture mutations: a different deviation, an extra
			// suppression, a new revision, a new entity bound to it, and a
			// changed local value.
			Assert.IsTrue(access.SetEffective(entity1, new FlyweightMovementConfig { Speed = 11f, Footwear = 2 }));
			SuppressNative(entity2, ordinal: 0);

			var rev2 = registry.PublishRevision(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 13f, Footwear = 5 }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			});

			var entity4 = SpawnCanonical();
			Assert.IsTrue(access.TryBind(entity4, rev2));
			Assert.IsTrue(Descriptor(entity3).TryReplaceComponent(new FlyweightLocalMarker { Value = 99 }));

			Assert.IsTrue(store.Restore(10));

			// Complete replay equality against the oracle (pre-capture state).
			AssertEffectiveMatches(oracle1, access, entity1);
			AssertEffectiveMatches(oracle2, access, entity2);

			// Binding state, version, and suppression survive exactly.
			Assert.AreEqual(EFlyweightBindingState.Valid, access.GetBindingState(entity1));
			Assert.AreEqual(version1, InspectVersion(entity1));
			Assert.AreEqual(version2, InspectVersion(entity2));

			Assert.IsTrue(access.TryInspect(entity2, out var inspection2));
			Assert.AreEqual(gruntRef, inspection2.Record);
			Assert.AreEqual(1u, inspection2.RecordRevision);

			// The suppressed component is suppressed; the post-capture
			// suppression of movement is gone.
			Assert.AreEqual(EFlyweightEffectiveSource.Suppressed,
				access.TryResolveEffective<FlyweightEnumTag>(entity2, out var suppressedEnum) ? suppressedEnum.Source : (EFlyweightEffectiveSource)0);
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic,
				access.TryResolveEffective<FlyweightMovementConfig>(entity2, out var intrinsicMovement) ? intrinsicMovement.Source : (EFlyweightEffectiveSource)0);

			// Record content: the captured revisions survive; post-capture
			// publications are erased.
			Assert.IsTrue(registry.TryResolve(in gruntRef, out var resolvedGrunt));
			Assert.AreEqual(1u, resolvedGrunt.Revision);
			Assert.IsTrue(registry.TryGetComponent(in gruntRef, MovementId, out FlyweightMovementConfig gruntMovement));
			Assert.AreEqual(5.5f, gruntMovement.Speed);
			Assert.IsFalse(registry.TryResolve(in rev2, out _));
			Assert.IsTrue(registry.TryResolve(in eliteRef, out _));
			Assert.IsTrue(registry.TryResolve(in loadoutRef, out _));
			Assert.IsTrue(registry.TryGetComponent(in loadoutRef, LoadoutId, out FlyweightLoadout restoredLoadout));
			CollectionAssert.AreEqual(new[] { "bandage", "rations" }, restoredLoadout.Items);

			// The post-capture entity is despawned with its binding.
			Assert.IsFalse(manager.TryGetEntity(entity4, out _));

			// Ordinary local state survives unchanged (captured value).
			Assert.IsTrue(Descriptor(entity3).TryGetComponent<FlyweightLocalMarker>(out var marker));
			Assert.AreEqual(42, marker.Value);

			// Binding declarations: the two resolvable bindings of the domain.
			Assert.AreEqual(1, captured.FlyweightBindings.Length);
			Assert.AreEqual(DomainId, captured.FlyweightBindings[0].DomainId);
			Assert.AreEqual(2, captured.FlyweightBindings[0].Bindings.Length);

			// The round-trip is equality-preserving: a re-capture of the
			// restored state equals the captured snapshot.
			store.Capture(10);
			Assert.IsTrue(store.TryGet(10, out var recaptured));
			Assert.IsTrue(captured.StateEquals(recaptured));
		}

		#endregion

		#region Validation failures

		[Test]
		public void US2_MissingRecord_RestoreFailsBeforeWrite_UniverseUnchanged()
		{
			var gruntRef = PublishGrunt();
			var entity1 = SpawnCanonical();
			Assert.IsTrue(access.TryBind(entity1, gruntRef));

			store.Capture(10);
			Assert.IsTrue(store.TryGet(10, out var captured));

			// Tamper: drop the declared record while the binding declaration
			// still references it.
			captured.FlyweightRegistries[0].Records = Array.Empty<IntrinsicRecordSnapshot>();

			Assert.IsFalse(store.Restore(10));

			// The universe is unchanged: the binding still resolves and the
			// record is intact.
			Assert.AreEqual(EFlyweightBindingState.Valid, access.GetBindingState(entity1));
			Assert.IsTrue(registry.TryResolve(in gruntRef, out _));
			Assert.IsTrue(access.TryResolveEffective<FlyweightMovementConfig>(entity1, out var movement));
			Assert.AreEqual(EFlyweightEffectiveSource.Intrinsic, movement.Source);
			Assert.AreEqual(5.5f, movement.Value.Speed);
		}

		[Test]
		public void US3_HashMismatch_RestoreFailsBeforeWrite_UniverseUnchanged()
		{
			var gruntRef = PublishGrunt();
			var entity1 = SpawnCanonical();
			Assert.IsTrue(access.TryBind(entity1, gruntRef));

			store.Capture(10);
			Assert.IsTrue(store.TryGet(10, out var captured));

			// Tamper: change a component value while keeping the pinned hash.
			captured.FlyweightRegistries[0].Records[0].ComponentValues[0] =
				new FlyweightMovementConfig { Speed = 99f, Footwear = 2 };

			Assert.IsFalse(store.Restore(10));

			Assert.AreEqual(EFlyweightBindingState.Valid, access.GetBindingState(entity1));
			Assert.IsTrue(registry.TryGetComponent(in gruntRef, MovementId, out FlyweightMovementConfig movement));
			Assert.AreEqual(5.5f, movement.Speed);
		}

		#endregion

		#region Adversarial

		[Test]
		public void US4_StaleReference_DoesNotResolveAfterRestore()
		{
			var staleRef = PublishGrunt();
			Assert.IsTrue(registry.TryRetire(in staleRef), "The unbound record retires before capture");

			store.Capture(10);
			Assert.IsTrue(store.Restore(10));

			// The pre-retirement reference stays stale across the restore.
			Assert.IsFalse(registry.TryResolve(in staleRef, out _));

			// A post-restore publication reuses the freed slot at the restored
			// generation; the stale reference does not alias it.
			var eliteRef = PublishElite();
			Assert.IsTrue(registry.TryResolve(in eliteRef, out _));
			Assert.IsFalse(registry.TryResolve(in staleRef, out _));
		}

		[Test]
		public void US5_RestoreIntoUniverseWithLiveDifferentGenerationEntities()
		{
			var gruntRef = PublishGrunt();
			var entity1 = SpawnCanonical();
			Assert.IsTrue(access.TryBind(entity1, gruntRef));

			var oracle1 = new FlyweightFlattenedOracle(registry);
			oracle1.Bind(gruntRef);

			store.Capture(10);

			// Post-capture: a new canonical entity (different generation), a
			// new revision, and a binding to it.
			var rev2 = registry.PublishRevision(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 13f, Footwear = 5 }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			});

			var entity4 = SpawnCanonical();
			Assert.IsTrue(access.TryBind(entity4, rev2));

			Assert.IsTrue(store.Restore(10));

			// The different-generation entity is despawned and its record
			// erased; the captured state is exact.
			Assert.IsFalse(manager.TryGetEntity(entity4, out _));
			Assert.IsFalse(registry.TryResolve(in rev2, out _));
			Assert.IsTrue(registry.TryResolve(in gruntRef, out _));
			AssertEffectiveMatches(oracle1, access, entity1);
			Assert.AreEqual(EFlyweightBindingState.Valid, access.GetBindingState(entity1));
		}

		[Test]
		public void US6_RecordRetiredBetweenCaptureAndRestore_PreventedByRetentionLease()
		{
			var gruntRef = PublishGrunt();
			var eliteRef = PublishElite();
			var entity1 = SpawnCanonical();
			Assert.IsTrue(access.TryBind(entity1, gruntRef));

			store.Capture(10);

			// The snapshot's retention leases prevent retirement of the
			// captured records between capture and restore.
			Assert.IsFalse(registry.TryRetire(in gruntRef), "A bound record cannot be retired");
			Assert.IsFalse(registry.TryRetire(in eliteRef), "A captured record cannot be retired");

			Assert.IsTrue(store.Restore(10));

			Assert.IsTrue(registry.TryResolve(in gruntRef, out _));
			Assert.IsTrue(registry.TryResolve(in eliteRef, out _));
			Assert.IsFalse(registry.TryRetire(in eliteRef), "Retention is re-acquired after the restore");
		}

		[Test]
		public void US7_LeaseReconstruction_BindingsAndRetentionAfterRestore()
		{
			var gruntRef = PublishGrunt();
			var eliteRef = PublishElite();
			var entity1 = SpawnCanonical();
			Assert.IsTrue(access.TryBind(entity1, gruntRef));

			store.Capture(10);
			Assert.IsTrue(store.Restore(10));

			// The rebuilt binding lease holds the bound record.
			Assert.IsFalse(registry.TryRetire(in gruntRef));

			// Re-acquired retention holds the captured unbound record.
			Assert.IsFalse(registry.TryRetire(in eliteRef));

			// Clearing the store releases the retention; the binding lease
			// (surface-owned) keeps the bound record protected.
			store.Clear();
			Assert.IsTrue(registry.TryRetire(in eliteRef), "Retention released with the snapshot");
			Assert.IsFalse(registry.TryRetire(in gruntRef), "The binding lease still holds the record");
		}

		[Test]
		public void US8_SnapshotEquality_SemanticNotOperational()
		{
			var gruntRef = PublishGrunt();
			var entity1 = SpawnCanonical();
			Assert.IsTrue(access.TryBind(entity1, gruntRef));
			Assert.IsTrue(access.SetEffective(entity1, new FlyweightMovementConfig { Speed = 7f, Footwear = 2 }));

			store.Capture(10);
			Assert.IsTrue(store.TryGet(10, out var captured));

			store.Capture(11);
			Assert.IsTrue(store.TryGet(11, out var second));
			Assert.IsTrue(captured.StateEquals(second), "An unchanged state captures equal snapshots");

			// An operational lease does not change semantic state.
			var operationalLease = registry.AcquireLease(gruntRef);
			store.Capture(12);
			Assert.IsTrue(store.TryGet(12, out var withLease));
			Assert.IsTrue(captured.StateEquals(withLease), "Reference counts are not snapshot content");
			operationalLease.Registry.ReleaseLease(operationalLease);

			// A semantic deviation does.
			Assert.IsTrue(access.SetEffective(entity1, new FlyweightMovementConfig { Speed = 11f, Footwear = 2 }));
			store.Capture(13);
			Assert.IsTrue(store.TryGet(13, out var mutated));
			Assert.IsFalse(captured.StateEquals(mutated), "A changed deviation is semantic state");

			// The round-trip is equality-preserving.
			Assert.IsTrue(store.Restore(10));
			store.Capture(10);
			Assert.IsTrue(store.TryGet(10, out var recaptured));
			Assert.IsTrue(captured.StateEquals(recaptured));
		}

		[Test]
		public void US9_EmptyNoFlyweightSnapshot_StillWorks()
		{
			using var bareUniverse = new EntityUniverse(UniverseId + 100);
			using var bareManager = new ArchECSEntityManager(worldId: 0);
			bareUniverse.TryRegisterDomain(DomainId, bareManager);

			var bareStore = new UniverseSnapshotStore(bareUniverse);
			Assert.IsTrue(bareUniverse.TrySpawnCanonical(new SpawnRequest(), DomainId, out _, out _));

			bareStore.Capture(10);
			Assert.IsTrue(bareStore.TryGet(10, out var bare));
			Assert.AreEqual(0, bare.FlyweightRegistries.Length);
			Assert.AreEqual(0, bare.FlyweightBindings.Length);

			bareStore.Capture(11);
			Assert.IsTrue(bareStore.TryGet(11, out var bareSecond));
			Assert.IsTrue(bare.StateEquals(bareSecond));

			Assert.IsTrue(bareStore.Restore(11));
		}

		[Test]
		public void US10_CaptureDuringInFlightStructuralWork_Throws()
		{
			PublishGrunt();

			universe.QueueSpawn(new SpawnRequest(), DomainId);

			Assert.Throws<InvalidOperationException>(() => store.Capture(1));
			Assert.IsFalse(store.TryGet(1, out _), "A rejected capture never lands in the store");

			universe.DrainStructuralCommands();
			store.Capture(1);

			Assert.IsTrue(store.TryGet(1, out var captured));
			Assert.AreEqual(1, captured.FlyweightRegistries.Length);
			Assert.AreEqual(1, captured.FlyweightBindings.Length);
		}

		[Test]
		public void US11_DoubleRestore_Idempotency()
		{
			var gruntRef = PublishGrunt();
			var entity1 = SpawnCanonical();
			Assert.IsTrue(access.TryBind(entity1, gruntRef));
			Assert.IsTrue(access.SetEffective(entity1, new FlyweightMovementConfig { Speed = 7f, Footwear = 2 }));

			var oracle1 = new FlyweightFlattenedOracle(registry);
			oracle1.Bind(gruntRef);
			oracle1.SetEffective(typeof(FlyweightMovementConfig), new FlyweightMovementConfig { Speed = 7f, Footwear = 2 });

			var version1 = InspectVersion(entity1);

			store.Capture(10);

			var rev2 = registry.PublishRevision(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 13f, Footwear = 5 }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			});

			var entity4 = SpawnCanonical();
			Assert.IsTrue(access.TryBind(entity4, rev2));

			Assert.IsTrue(store.Restore(10));
			Assert.IsTrue(store.Restore(10), "A second restore is an idempotent rebuild");

			AssertEffectiveMatches(oracle1, access, entity1);
			Assert.AreEqual(version1, InspectVersion(entity1));
			Assert.IsFalse(manager.TryGetEntity(entity4, out _));
			Assert.IsFalse(registry.TryResolve(in rev2, out _));
			Assert.IsTrue(registry.TryResolve(in gruntRef, out _));
		}

		#endregion
	}
}