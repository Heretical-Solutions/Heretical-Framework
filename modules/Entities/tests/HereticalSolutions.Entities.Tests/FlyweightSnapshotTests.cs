using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Multiworld;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Intrinsic-registry snapshot participation and flyweight-binding
	/// snapshot participation, proven at the registry and surface level:
	/// capture completeness, exact same-registry restore, the honest
	/// validation failures (epoch mismatch, catalog incompatibility, content
	/// hash mismatch, schema version, allocator tampering), stale-reference
	/// and slot-reuse generation guarantees, all-or-nothing retention leases,
	/// the versioned payload encode/decode round-trip, binding-declaration
	/// capture (resolvable bindings only), and binding-lease reconstruction
	/// after a registry reset.
	/// </summary>
	public class FlyweightSnapshotTests
	{
		private const uint MovementId = 1;

		private const uint TagId = 2;

		private const uint EnumTagId = 3;

		private const uint LoadoutId = 4;

		private const string Domain = "FlyweightSnapshotDomain";

		private IntrinsicRegistry registry;

		private ArchECSEntityManager manager;

		private EntityChangeTracker tracker;

		private FlyweightEntityAccess access;

		private IntrinsicDefinitionId grunt;

		private IntrinsicDefinitionId elite;

		private IntrinsicDefinitionId loadout;

		[SetUp]
		public void SetUp()
		{
			registry = new IntrinsicRegistry();
			registry.RegisterComponent<FlyweightMovementConfig>(MovementId, Domain);
			registry.RegisterComponent<FlyweightNamedTag>(TagId, Domain);
			registry.RegisterComponent<FlyweightEnumTag>(EnumTagId, Domain);
			registry.RegisterComponent<FlyweightLoadout>(LoadoutId, Domain, new CopyingLoadoutPolicy());

			grunt = new IntrinsicDefinitionId("Unit.Orc.Grunt");
			elite = new IntrinsicDefinitionId("Unit.Orc.Elite");
			loadout = new IntrinsicDefinitionId("Item.Loadout.Basic");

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

		#region Capture

		[Test]
		public void SN1_CaptureSnapshot_CapturesCatalogRecordsAndAllocator()
		{
			var gruntRef = PublishGrunt();
			var eliteRef = PublishElite();

			var snapshot = registry.CaptureSnapshot();

			Assert.AreEqual(IntrinsicRegistrySnapshot.CurrentSchemaVersion, snapshot.SchemaVersion);
			Assert.AreEqual(registry.GetRegistryEpoch(), snapshot.RegistryEpoch);

			Assert.AreEqual(4, snapshot.Registrations.Length);
			Assert.AreEqual(MovementId, snapshot.Registrations[0].ComponentId);
			Assert.AreEqual(typeof(FlyweightMovementConfig).FullName, snapshot.Registrations[0].ComponentType);
			Assert.AreEqual(0, snapshot.Registrations[0].Ordinal);
			Assert.AreEqual(Domain, snapshot.Registrations[0].OwningDomain);
			Assert.IsFalse(snapshot.Registrations[0].HasPayloadPolicy);
			Assert.AreEqual(LoadoutId, snapshot.Registrations[3].ComponentId);
			Assert.IsTrue(snapshot.Registrations[3].HasPayloadPolicy);

			Assert.AreEqual(2, snapshot.Records.Length);
			Assert.AreEqual(0, snapshot.Records[0].Slot);
			Assert.AreEqual(0u, snapshot.Records[0].Generation);
			Assert.AreEqual(grunt.Value, snapshot.Records[0].DefinitionId);
			Assert.AreEqual(1u, snapshot.Records[0].Revision);
			Assert.AreEqual(Domain, snapshot.Records[0].OwningDomain);
			Assert.AreEqual(32, snapshot.Records[0].ContentHash.Length);
			Assert.AreEqual(1, snapshot.Records[1].Slot);
			Assert.AreEqual(elite.Value, snapshot.Records[1].DefinitionId);

			// Component ids sorted ascending; values parallel.
			CollectionAssert.IsOrdered(snapshot.Records[0].ComponentIds);
			Assert.AreEqual(3, snapshot.Records[0].ComponentIds.Length);
			Assert.AreEqual(3, snapshot.Records[0].ComponentValues.Length);
			Assert.IsInstanceOf<FlyweightMovementConfig>(snapshot.Records[0].ComponentValues[0]);

			Assert.AreEqual(2, snapshot.SlotCount);
			Assert.AreEqual(2, snapshot.Generations.Length);
			Assert.AreEqual(0, snapshot.Generations[0]);
			Assert.AreEqual(0, snapshot.FreeSlots.Length);

			// The captured values reproduce the published content.
			Assert.IsTrue(registry.TryGetComponent(
				in gruntRef,
				MovementId,
				out FlyweightMovementConfig capturedMovement));
			Assert.AreEqual(5.5f, capturedMovement.Speed);
			Assert.AreEqual(9f, ((FlyweightMovementConfig)snapshot.Records[1].ComponentValues[0]).Speed);
		}

		[Test]
		public void SN2_CaptureThenRestore_SameRegistry_RebuildsExactState()
		{
			var gruntRef = PublishGrunt();
			var snapshot = registry.CaptureSnapshot();

			// Mutate after capture: a new revision and a new record.
			var gruntRev2 = registry.PublishRevision(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 11f, Footwear = 4 }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			});
			var eliteRef = PublishElite();

			// Restore the captured state exactly.
			Assert.IsTrue(registry.TryRestoreSnapshot(in snapshot, out _));

			Assert.IsTrue(registry.TryResolve(in gruntRef, out var resolved));
			Assert.AreEqual(grunt, resolved.DefinitionId);
			Assert.AreEqual(1u, resolved.Revision);

			Assert.IsFalse(registry.TryResolve(in gruntRev2, out _), "The post-capture revision is erased by the restore");
			Assert.IsFalse(registry.TryResolve(in eliteRef, out _), "The post-capture record is erased by the restore");

			Assert.IsTrue(registry.TryGetComponent(in gruntRef, MovementId, out FlyweightMovementConfig movement));
			Assert.AreEqual(5.5f, movement.Speed, "The restored record carries the captured content");

			// A second restore is an idempotent rebuild.
			Assert.IsTrue(registry.TryRestoreSnapshot(in snapshot, out _));
			Assert.IsTrue(registry.TryResolve(in gruntRef, out _));
			Assert.IsFalse(registry.TryResolve(in gruntRev2, out _));
		}

		#endregion

		#region Validation

		[Test]
		public void SN3_Restore_DifferentRegistry_EpochMismatch_Fails()
		{
			PublishGrunt();
			var snapshot = registry.CaptureSnapshot();

			var other = new IntrinsicRegistry();
			other.RegisterComponent<FlyweightMovementConfig>(MovementId, Domain);
			other.RegisterComponent<FlyweightNamedTag>(TagId, Domain);
			other.RegisterComponent<FlyweightEnumTag>(EnumTagId, Domain);
			other.RegisterComponent<FlyweightLoadout>(LoadoutId, Domain, new CopyingLoadoutPolicy());

			Assert.AreNotEqual(registry.GetRegistryEpoch(), other.GetRegistryEpoch());
			Assert.IsFalse(other.TryRestoreSnapshot(in snapshot, out var failure));
			StringAssert.Contains("epoch", failure);

			// The target registry is untouched: it holds no records.
			Assert.IsFalse(other.TryResolve(
				new IntrinsicRef(snapshot.RegistryEpoch, 0, 0, 1),
				out _));
		}

		[Test]
		public void SN4_Restore_RegistrationMismatch_Fails()
		{
			PublishGrunt();
			var snapshot = registry.CaptureSnapshot();

			// Tamper: the snapshot declares a different component type for a
			// captured schema id — the catalog is incompatible, so the restore
			// fails before any write. (A different registry instance fails the
			// epoch check first — SN3; the catalog check is proven here through
			// a tampered declaration.)
			snapshot.Registrations[0].ComponentType = "System.Int32";

			Assert.IsFalse(registry.TryRestoreSnapshot(in snapshot, out var failure));
			StringAssert.Contains("registered as", failure);

			// The registry is unchanged: the original record still resolves.
			Assert.IsTrue(registry.TryResolve(
				new IntrinsicRef(snapshot.RegistryEpoch, 0, 0, 1),
				out _));
		}

		[Test]
		public void SN5_Restore_TamperedPayload_HashMismatch_FailsBeforeWrite()
		{
			var gruntRef = PublishGrunt();
			var snapshot = registry.CaptureSnapshot();

			// Tamper: change a component value while keeping the pinned hash.
			var tampered = new FlyweightMovementConfig { Speed = 99f, Footwear = 2 };
			snapshot.Records[0].ComponentValues[0] = tampered;

			Assert.IsFalse(registry.TryRestoreSnapshot(in snapshot, out var failure));
			StringAssert.Contains("content hash", failure);

			// The registry is unchanged: the original record still resolves
			// with its original content.
			Assert.IsTrue(registry.TryGetComponent(in gruntRef, MovementId, out FlyweightMovementConfig movement));
			Assert.AreEqual(5.5f, movement.Speed);
		}

		[Test]
		public void SN6_Restore_TamperedSchemaVersion_Fails()
		{
			PublishGrunt();
			var snapshot = registry.CaptureSnapshot();
			snapshot.SchemaVersion = 99;

			Assert.IsFalse(registry.TryRestoreSnapshot(in snapshot, out var failure));
			StringAssert.Contains("schema version", failure);
		}

		[Test]
		public void SN7_Restore_AllocatorTampering_Fails()
		{
			PublishGrunt();
			var eliteRef = PublishElite();
			Assert.IsTrue(registry.TryRetire(in eliteRef), "The unbound record retires, freeing its slot");

			var snapshot = registry.CaptureSnapshot();
			Assert.AreEqual(1, snapshot.Records.Length);
			CollectionAssert.AreEqual(new[] { 1 }, snapshot.FreeSlots);

			// (a) A free slot that aliases a captured record slot.
			snapshot.FreeSlots = new[] { 0 };
			Assert.IsFalse(registry.TryRestoreSnapshot(in snapshot, out var aliasFailure));
			StringAssert.Contains("alias", aliasFailure);

			// (b) A duplicate free slot.
			snapshot.FreeSlots = new[] { 1, 1 };
			Assert.IsFalse(registry.TryRestoreSnapshot(in snapshot, out var duplicateFailure));
			StringAssert.Contains("more than once", duplicateFailure);

			// (c) A record generation that disagrees with the allocator state.
			snapshot.FreeSlots = new[] { 1 };
			snapshot.Records[0].Generation = 5u;
			Assert.IsFalse(registry.TryRestoreSnapshot(in snapshot, out var generationFailure));
			StringAssert.Contains("generation", generationFailure);
			snapshot.Records[0].Generation = 0u;

			// (d) A generation count that disagrees with the slot count.
			snapshot.Generations = new uint[0];
			Assert.IsFalse(registry.TryRestoreSnapshot(in snapshot, out var countFailure));
			StringAssert.Contains("allocator state", countFailure);

			// The registry is unchanged throughout.
			Assert.IsTrue(registry.TryResolve(
				new IntrinsicRef(snapshot.RegistryEpoch, 0, 0, 1),
				out _));
		}

		[Test]
		public void SN8_StaleReference_DoesNotResolveAfterRestore_SlotReuseKeepsGenerations()
		{
			var gruntRef = PublishGrunt();
			Assert.IsTrue(registry.TryRetire(in gruntRef), "The unbound record retires");

			// Capture after the retirement: the slot is free at its bumped
			// generation; the retired revision is not snapshot content.
			var snapshot = registry.CaptureSnapshot();
			Assert.AreEqual(0, snapshot.Records.Length);
			CollectionAssert.AreEqual(new[] { 0 }, snapshot.FreeSlots);
			Assert.AreEqual(1u, snapshot.Generations[0]);

			Assert.IsTrue(registry.TryRestoreSnapshot(in snapshot, out _));

			// The pre-retirement reference stays stale: the slot's generation
			// no longer matches.
			Assert.IsFalse(registry.TryResolve(in gruntRef, out _));

			// A post-restore publication reuses the free slot at the restored
			// generation; the stale reference still does not alias it.
			var eliteRef = PublishElite();
			Assert.IsTrue(registry.TryResolve(in eliteRef, out _));
			Assert.IsFalse(registry.TryResolve(in gruntRef, out _));

			// Restoring again keeps the stale reference invalid.
			Assert.IsTrue(registry.TryRestoreSnapshot(in snapshot, out _));
			Assert.IsFalse(registry.TryResolve(in gruntRef, out _));
			Assert.IsFalse(registry.TryResolve(in eliteRef, out _));
		}

		[Test]
		public void SN9_RetentionLeases_HoldCapturedRecords_AllOrNothing()
		{
			var gruntRef = PublishGrunt();
			var eliteRef = PublishElite();
			var snapshot = registry.CaptureSnapshot();

			Assert.IsTrue(registry.TryAcquireSnapshotLeases(in snapshot, out var leases, out _));
			Assert.AreEqual(2, leases.Length);

			Assert.IsFalse(registry.TryRetire(in gruntRef), "A retained record cannot be retired");
			Assert.IsFalse(registry.TryRetire(in eliteRef), "A retained record cannot be retired");

			foreach (var lease in leases)
				lease.Registry.ReleaseLease(lease);

			Assert.IsTrue(registry.TryRetire(in gruntRef), "After release the record is retirement-eligible");
			Assert.IsTrue(registry.TryRetire(in eliteRef));

			// All-or-nothing: a snapshot declaring a record that does not
			// resolve acquires nothing and leaks nothing. Fresh definitions:
			// a retired definition cannot be republished.
			var gruntSecond = registry.Publish(new IntrinsicDefinitionId("Unit.Orc.Grunt2"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 7f, Footwear = 3 })
			});
			var eliteSecond = registry.Publish(new IntrinsicDefinitionId("Unit.Orc.Elite2"), new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 8f, Footwear = 4 })
			});

			var tampered = registry.CaptureSnapshot();

			var bogus = new IntrinsicRecordSnapshot
			{
				Slot = 99,
				Generation = 0,
				DefinitionId = "Unit.Bogus",
				Revision = 1,
				ComponentIds = new[] { MovementId },
				ComponentValues = new object[] { new FlyweightMovementConfig { Speed = 1f, Footwear = 1 } },
				ContentHash = new byte[32],
				OwningDomain = Domain
			};

			var withBogus = new List<IntrinsicRecordSnapshot>(tampered.Records) { bogus };
			tampered.Records = withBogus.ToArray();

			Assert.IsFalse(registry.TryAcquireSnapshotLeases(in tampered, out var leaked, out _));
			Assert.AreEqual(0, leaked.Length);

			Assert.IsTrue(registry.TryRetire(in gruntSecond), "The failed acquisition leaked no lease");
			Assert.IsTrue(registry.TryRetire(in eliteSecond));
		}

		#endregion

		#region Payload encoding

		[Test]
		public void SN10_EncodeDecode_RoundTrip_TypedValuesIncludingPolicyPayload()
		{
			PublishGrunt();
			var loadoutRef = PublishLoadout("bandage", "rations");
			var snapshot = registry.CaptureSnapshot();

			var encoded = IntrinsicRegistrySnapshot.EncodeComponentValues(snapshot);
			StringAssert.Contains("bandage", encoded);

			// Blank the decoded values, then decode through the registry's own
			// component registrations.
			for (int i = 0; i < snapshot.Records.Length; i++)
				snapshot.Records[i].ComponentValues = null;

			Assert.IsTrue(snapshot.TryDecodeComponentValues(
				encoded,
				componentId => registry.TryGetComponentType(componentId, out var type) ? type : null,
				out var failure));
			Assert.IsNull(failure);

			// The decoded snapshot validates: every content hash recomputes
			// from the decoded values, including the policy payload.
			Assert.IsTrue(registry.TryValidateSnapshot(in snapshot, out failure));

			Assert.IsTrue(registry.TryGetComponent(in loadoutRef, LoadoutId, out FlyweightLoadout decodedLoadout));
			CollectionAssert.AreEqual(new[] { "bandage", "rations" }, decodedLoadout.Items);
		}

		[Test]
		public void SN11_Decode_UnresolvableComponent_Fails()
		{
			PublishGrunt();
			var snapshot = registry.CaptureSnapshot();
			var encoded = IntrinsicRegistrySnapshot.EncodeComponentValues(snapshot);

			snapshot.Records[0].ComponentIds[0] = 999u;

			Assert.IsFalse(snapshot.TryDecodeComponentValues(
				encoded,
				componentId => registry.TryGetComponentType(componentId, out var type) ? type : null,
				out var failure));
			StringAssert.Contains("not resolvable", failure);
		}

		#endregion

		#region Surface binding participation

		[Test]
		public void SN12_CaptureBindings_DeclaresResolvableBindingsOnly_Sorted()
		{
			var gruntRef = PublishGrunt();
			var eliteRef = PublishElite();

			var first = Spawn();
			Assert.IsTrue(access.TryBind(first, gruntRef));

			var second = Spawn();
			Assert.IsTrue(access.TryBind(second, eliteRef));

			// An invalid binding (component present, record not resolving) is
			// entity-local state, not a declared binding.
			var third = Spawn();
			Assert.IsTrue(access.TryBind(third, gruntRef));
			Descriptor(third).TryReplaceComponent(new FlyweightBinding(
				new IntrinsicRef(registry.GetRegistryEpoch(), 99, 99, 99),
				2u,
				0UL,
				null));
			Assert.AreEqual(EFlyweightBindingState.Invalid, access.GetBindingState(third));

			// An unbound entity declares nothing.
			Spawn();

			var declarations = access.CaptureBindings();

			Assert.AreEqual(2, declarations.Count);
			Assert.AreEqual(first.Id, declarations[0].EntityId);
			Assert.AreEqual(first.Generation, declarations[0].EntityGeneration);
			Assert.AreEqual(0, declarations[0].EntityWorldId);
			Assert.AreEqual(gruntRef.RegistryEpoch, declarations[0].RecordRegistryEpoch);
			Assert.AreEqual(gruntRef.Slot, declarations[0].RecordSlot);
			Assert.AreEqual(gruntRef.Generation, declarations[0].RecordGeneration);
			Assert.AreEqual(gruntRef.Revision, declarations[0].RecordRevision);
			Assert.AreEqual(1u, declarations[0].Version);
			Assert.AreEqual(0UL, declarations[0].SuppressionMask);
			Assert.IsNull(declarations[0].SuppressionSpill);
			Assert.AreEqual(second.Id, declarations[1].EntityId);
			Assert.AreEqual(eliteRef.Revision, declarations[1].RecordRevision);
		}

		[Test]
		public void SN13_RebuildBindingLeases_ResetInvalidatesTrackedLeases()
		{
			var gruntRef = PublishGrunt();
			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, gruntRef));

			var snapshot = registry.CaptureSnapshot();

			// The restore resets the registry's lease state: the surface's
			// tracked lease is stale, and the record is retirement-eligible
			// until the leases are rebuilt.
			Assert.IsTrue(registry.TryRestoreSnapshot(in snapshot, out _));
			Assert.IsTrue(registry.TryRetire(in gruntRef), "The reset invalidated the tracked lease");
		}

		[Test]
		public void SN13b_RebuildBindingLeases_ReconstructsBindingLeases()
		{
			var gruntRef = PublishGrunt();

			var entity = Spawn();
			Assert.IsTrue(access.TryBind(entity, gruntRef));

			// A second entity whose binding component is natively replaced with
			// a stale reference: the rebuild must skip it (no lease).
			var invalid = Spawn();
			Assert.IsTrue(access.TryBind(invalid, gruntRef));
			Descriptor(invalid).TryReplaceComponent(new FlyweightBinding(
				new IntrinsicRef(registry.GetRegistryEpoch(), 98, 98, 98),
				1u,
				0UL,
				null));

			var snapshot = registry.CaptureSnapshot();
			Assert.IsTrue(registry.TryRestoreSnapshot(in snapshot, out _));

			access.RebuildBindingLeases();

			Assert.IsFalse(registry.TryRetire(in gruntRef), "The rebuilt binding lease holds the record");
			Assert.AreEqual(EFlyweightBindingState.Valid, access.GetBindingState(entity));
			Assert.AreEqual(EFlyweightBindingState.Invalid, access.GetBindingState(invalid));
		}

		[Test]
		public void SN14_RetiredRevision_LineageExtendsFromLatestCapturedRevision()
		{
			var first = PublishGrunt(5.5f, 2);
			var second = registry.PublishRevision(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 11f, Footwear = 4 }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			});

			Assert.IsTrue(registry.TryRetire(in second), "The unbound revision retires");

			var snapshot = registry.CaptureSnapshot();
			Assert.AreEqual(1, snapshot.Records.Length);
			Assert.AreEqual(1u, snapshot.Records[0].Revision);

			Assert.IsTrue(registry.TryRestoreSnapshot(in snapshot, out _));

			// The retired revision is not snapshot content.
			Assert.IsFalse(registry.TryResolve(grunt, 2u, out _));
			Assert.IsTrue(registry.TryResolve(grunt, 1u, out var liveFirst));
			Assert.AreEqual(first.Slot, liveFirst.Slot);

			// The definition extends from its latest captured revision; the
			// pre-retirement reference of the erased revision stays stale.
			var republished = registry.PublishRevision(grunt, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(MovementId, new FlyweightMovementConfig { Speed = 13f, Footwear = 5 }),
				new IntrinsicComponentEntry(TagId, new FlyweightNamedTag { Name = "Grunt" }),
				new IntrinsicComponentEntry(EnumTagId, new FlyweightEnumTag { Rarity = FlyweightRarity.Common })
			});
			Assert.IsTrue(registry.TryResolve(in republished, out _));
			Assert.IsFalse(registry.TryResolve(in second, out _));
		}

		#endregion
	}
}