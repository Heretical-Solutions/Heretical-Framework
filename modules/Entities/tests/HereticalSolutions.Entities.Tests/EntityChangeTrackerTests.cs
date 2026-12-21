using System;
using System.Collections.Generic;

using Arch.Core;

using NUnit.Framework;

using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Snapshots;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Change-tracking behaviour: every policy produces correct
	/// records, structural versions track membership separately from value
	/// changes, snapshot comparison diffs captures, restore rebases tracking,
	/// and the adversarial cases (policy mismatch, natively destroyed
	/// entities, recycled slots, double records, foreign references) behave
	/// as documented.
	/// </summary>
	public class EntityChangeTrackerTests
	{
		private static ArchECSEntityManager NewManager()
		{
			return new ArchECSEntityManager(worldId: 0);
		}

		private static EntityRef SpawnWithPosition(ArchECSEntityManager manager, float x)
		{
			Assert.IsTrue(manager.TrySpawn(
				new SpawnRequest().WithOverrides(new[] { ComponentOverride.Create(new TestPosition { X = x }) }),
				out var descriptor,
				out var error),
				$"Spawn failed: {error}");
			return descriptor.Ref;
		}

		private static List<EntityChangeRecord> Drain(EntityChangeTracker tracker)
		{
			return new List<EntityChangeRecord>(tracker.DrainChanges());
		}

		private static bool HasRecord(
			IReadOnlyList<EntityChangeRecord> records,
			EntityRef entity,
			EEntityChangeKind kind,
			Type componentType = null)
		{
			foreach (var record in records)
			{
				if (record.Entity == entity && record.Kind == kind && record.ComponentType == componentType)
					return true;
			}

			return false;
		}

		#region Construction

		[Test]
		public void Constructor_RejectsNullManagerAndUnknownPolicy()
		{
			Assert.Throws<ArgumentNullException>(
				() => new EntityChangeTracker(null, EEntityChangeTrackingPolicy.ExplicitRecording));

			using var manager = NewManager();
			Assert.Throws<ArgumentOutOfRangeException>(
				() => new EntityChangeTracker(manager, (EEntityChangeTrackingPolicy)99));
		}

		[Test]
		public void Construction_ExposesManagerAndPolicy()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.SystemDeclaredWrites);

			Assert.AreSame(manager, tracker.Manager);
			Assert.AreEqual(EEntityChangeTrackingPolicy.SystemDeclaredWrites, tracker.Policy);
			Assert.AreEqual(0, tracker.PendingChangeCount);
		}

		#endregion

		#region ExplicitRecording policy

		[Test]
		public void ExplicitPolicy_RecordsEveryKindWithCorrectSequence()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);

			var spawned = SpawnWithPosition(manager, 1f);
			Assert.IsTrue(tracker.RecordEntitySpawned(spawned));

			Assert.IsTrue(((IEntityWithComponents)(manager.TryGetEntity(spawned, out var d) ? d : null))
				.TryAddComponent(new TestHealth { Value = 5 }));
			Assert.IsTrue(tracker.RecordComponentAdded<TestHealth>(spawned));

			Assert.IsTrue(tracker.RecordComponentChanged<TestPosition>(spawned));

			Assert.IsTrue(((IEntityWithComponents)(manager.TryGetEntity(spawned, out var d2) ? d2 : null))
				.TryRemoveComponent<TestHealth>());
			Assert.IsTrue(tracker.RecordComponentRemoved<TestHealth>(spawned));

			var records = Drain(tracker);
			Assert.AreEqual(4, records.Count);

			Assert.AreEqual(EEntityChangeKind.EntitySpawned, records[0].Kind);
			Assert.IsNull(records[0].ComponentType);
			Assert.AreEqual(1, records[0].Sequence);

			Assert.AreEqual(EEntityChangeKind.ComponentAdded, records[1].Kind);
			Assert.AreEqual(typeof(TestHealth), records[1].ComponentType);
			Assert.AreEqual(2, records[1].Sequence);
			Assert.IsTrue(records[1].IsStructural);

			Assert.AreEqual(EEntityChangeKind.ComponentChanged, records[2].Kind);
			Assert.AreEqual(typeof(TestPosition), records[2].ComponentType);
			Assert.AreEqual(3, records[2].Sequence);
			Assert.IsFalse(records[2].IsStructural);

			Assert.AreEqual(EEntityChangeKind.ComponentRemoved, records[3].Kind);
			Assert.AreEqual(typeof(TestHealth), records[3].ComponentType);
			Assert.AreEqual(4, records[3].Sequence);

			Assert.AreEqual(0, tracker.PendingChangeCount);
			Assert.AreEqual(0, Drain(tracker).Count);
		}

		[Test]
		public void ExplicitPolicy_RejectsClaimsThatDidNotHappen()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);

			var reference = SpawnWithPosition(manager, 1f);

			// The entity carries TestPosition but not TestHealth.
			Assert.IsFalse(tracker.RecordComponentAdded<TestHealth>(reference),
				"A record must not claim an add that did not happen");
			Assert.IsFalse(tracker.RecordComponentRemoved<TestPosition>(reference),
				"A record must not claim a removal while the component is present");
			Assert.IsTrue(tracker.RecordComponentChanged<TestPosition>(reference));
			Assert.IsTrue(tracker.RecordComponentAdded<TestPosition>(reference),
				"The component is present (it was added at spawn): the claim is valid");
		}

		[Test]
		public void ExplicitPolicy_RejectsForeignAndDeadReferences()
		{
			using var simulation = NewManager();
			using var events = new ArchECSEntityManager(worldId: 1);
			var tracker = new EntityChangeTracker(simulation, EEntityChangeTrackingPolicy.ExplicitRecording);

			var foreign = SpawnWithPosition(events, 7f);
			Assert.IsFalse(tracker.RecordEntitySpawned(foreign));
			Assert.IsFalse(tracker.RecordEntityDespawned(foreign));
			Assert.IsFalse(tracker.RecordComponentChanged<TestPosition>(foreign));

			var local = SpawnWithPosition(simulation, 2f);
			simulation.TryDespawn(local);
			Assert.IsFalse(tracker.RecordComponentChanged<TestPosition>(local),
				"A dead entity cannot carry a value change");
			Assert.IsFalse(tracker.RecordEntitySpawned(EntityRef.None));
			Assert.IsFalse(tracker.RecordComponentAdded<TestPosition>(new EntityRef(999, 0, 0)),
				"An unregistered reference is not live");
		}

		[Test]
		public void ExplicitPolicy_DespawnRecordIsWorldValidAndRetiresTheVersion()
		{
			using var simulation = NewManager();
			using var events = new ArchECSEntityManager(worldId: 1);
			var tracker = new EntityChangeTracker(simulation, EEntityChangeTrackingPolicy.ExplicitRecording);

			var local = SpawnWithPosition(simulation, 1f);
			Assert.IsTrue(tracker.RecordEntitySpawned(local));
			Assert.IsTrue(tracker.TryGetStructuralVersion(local, out long version));
			Assert.AreEqual(1, version);

			var foreign = SpawnWithPosition(events, 2f);
			Assert.IsFalse(tracker.RecordEntityDespawned(foreign));

			simulation.TryDespawn(local);
			Assert.IsTrue(tracker.RecordEntityDespawned(local));
			Assert.IsFalse(tracker.TryGetStructuralVersion(local, out _),
				"A despawn retires the structural version");

			Assert.IsFalse(tracker.RecordEntityDespawned(EntityRef.None));
		}

		#endregion

		#region Structural versions

		[Test]
		public void StructuralVersions_AdvanceOnMembershipOnly()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);

			var reference = SpawnWithPosition(manager, 1f);
			Assert.IsFalse(tracker.TryGetStructuralVersion(reference, out _));

			Assert.IsTrue(tracker.RecordEntitySpawned(reference));
			Assert.IsTrue(tracker.TryGetStructuralVersion(reference, out long version));
			Assert.AreEqual(1, version);

			Assert.IsTrue(((IEntityWithComponents)(manager.TryGetEntity(reference, out var d) ? d : null))
				.TryAddComponent(new TestHealth { Value = 1 }));
			Assert.IsTrue(tracker.RecordComponentAdded<TestHealth>(reference));
			Assert.IsTrue(tracker.TryGetStructuralVersion(reference, out version));
			Assert.AreEqual(2, version);

			Assert.IsTrue(tracker.RecordComponentChanged<TestPosition>(reference));
			Assert.IsTrue(tracker.TryGetStructuralVersion(reference, out version));
			Assert.AreEqual(2, version, "A value change must not advance the structural version");

			Assert.IsTrue(((IEntityWithComponents)(manager.TryGetEntity(reference, out var d2) ? d2 : null))
				.TryRemoveComponent<TestHealth>());
			Assert.IsTrue(tracker.RecordComponentRemoved<TestHealth>(reference));
			Assert.IsTrue(tracker.TryGetStructuralVersion(reference, out version));
			Assert.AreEqual(3, version);
		}

		#endregion

		#region SystemDeclaredWrites policy

		[Test]
		public void SystemDeclaredWrites_WrapperRecordsSuccessfulWritesOnly()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.SystemDeclaredWrites);

			var reference = SpawnWithPosition(manager, 1f);

			Assert.IsTrue(tracker.TryGetTrackedEntity(reference, out var tracked));
			Assert.IsNotNull(tracked);
			Assert.AreEqual(reference, tracked.Ref);

			// Add succeeds and records.
			Assert.IsTrue(tracked.TryAddComponent(new TestHealth { Value = 3 }));
			// Add again fails (already present) and records nothing.
			Assert.IsFalse(tracked.TryAddComponent(new TestHealth { Value = 4 }));

			// Replace succeeds and records.
			Assert.IsTrue(tracked.TryReplaceComponent(new TestPosition { X = 9 }));

			// Replace of an absent type fails and records nothing.
			Assert.IsFalse(tracked.TryReplaceComponent(new TestHealth2Marker { Value = 1 }));

			// Remove succeeds and records.
			Assert.IsTrue(tracked.TryRemoveComponent<TestHealth>());
			// Remove again fails and records nothing.
			Assert.IsFalse(tracked.TryRemoveComponent<TestHealth>());

			var records = Drain(tracker);
			Assert.AreEqual(3, records.Count);
			Assert.AreEqual(EEntityChangeKind.ComponentAdded, records[0].Kind);
			Assert.AreEqual(typeof(TestHealth), records[0].ComponentType);
			Assert.AreEqual(EEntityChangeKind.ComponentChanged, records[1].Kind);
			Assert.AreEqual(typeof(TestPosition), records[1].ComponentType);
			Assert.AreEqual(EEntityChangeKind.ComponentRemoved, records[2].Kind);
			Assert.AreEqual(typeof(TestHealth), records[2].ComponentType);
		}

		[Test]
		public void SystemDeclaredWrites_WrapperPassesThroughReadsAndIdentity()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.SystemDeclaredWrites);

			var reference = SpawnWithPosition(manager, 5f);
			Assert.IsTrue(tracker.TryGetTrackedEntity(reference, out var tracked));

			Assert.IsTrue(tracked.IsAlive);
			Assert.AreEqual(reference, tracked.Ref);
			Assert.IsNotNull(tracked.EntityObject);

			Assert.IsTrue(tracked.HasComponents);
			Assert.IsTrue(tracked.HasComponent<TestPosition>());
			Assert.IsFalse(tracked.HasComponent<TestHealth>());
			Assert.IsTrue(tracked.TryGetComponent(out TestPosition position));
			Assert.AreEqual(5f, position.X);
			Assert.IsTrue(tracked.TryGetComponent(typeof(TestPosition), out object boxed));
			Assert.IsInstanceOf<TestPosition>(boxed);
		}

		[Test]
		public void SystemDeclaredWrites_NonComponentDescriptorIsRejected()
		{
			using var manager = new NonComponentEntityManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.SystemDeclaredWrites);

			Assert.IsTrue(manager.TrySpawn(new SpawnRequest(), out _, out _));

			foreach (var reference in manager.AllRefs)
			{
				Assert.IsFalse(tracker.TryGetTrackedEntity(reference, out var tracked));
				Assert.IsNull(tracked);
			}
		}

		#endregion

		#region Policy enforcement

		[Test]
		public void PolicyMismatch_OtherMechanismsAreRejected()
		{
			using var manager = NewManager();
			var reference = SpawnWithPosition(manager, 1f);

			var explicitTracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);
			Assert.Throws<InvalidOperationException>(
				() => explicitTracker.TryGetTrackedEntity(reference, out _));
			Assert.Throws<InvalidOperationException>(
				() => explicitTracker.CollectChanges(null, null));

			var wrapperTracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.SystemDeclaredWrites);
			Assert.Throws<InvalidOperationException>(() => wrapperTracker.RecordEntitySpawned(reference));
			Assert.Throws<InvalidOperationException>(() => wrapperTracker.RecordComponentChanged<TestPosition>(reference));
			Assert.Throws<InvalidOperationException>(() => wrapperTracker.CollectChanges(null, null));

			var snapshotTracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.SnapshotComparison);
			Assert.Throws<InvalidOperationException>(() => snapshotTracker.RecordEntitySpawned(reference));
			Assert.Throws<InvalidOperationException>(
				() => snapshotTracker.TryGetTrackedEntity(reference, out _));
		}

		#endregion

		#region SnapshotComparison policy

		[Test]
		public void SnapshotComparison_DiffProducesRecordsForEveryChangeKind()
		{
			using var manager = NewManager();
			var store = new SnapshotRingBuffer(manager);
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.SnapshotComparison);

			var kept = SpawnWithPosition(manager, 1f);
			Assert.IsTrue(((IEntityWithComponents)(manager.TryGetEntity(kept, out var keptDescriptor) ? keptDescriptor : null))
				.TryAddComponent(new TestHealth { Value = 10 }));

			// The despawn candidate exists in the first capture: a snapshot diff
			// observes capture points, so an entity spawned AND despawned between
			// two captures is invisible to the policy by nature.
			var removedEntity = SpawnWithPosition(manager, 3f);

			store.Capture(1);

			// Mutations: spawn a new entity, despawn one, add/remove/change components.
			var added = SpawnWithPosition(manager, 2f);
			manager.TryDespawn(removedEntity);

			var keptComponents = (IEntityWithComponents)(manager.TryGetEntity(kept, out var keptDescriptor2) ? keptDescriptor2 : null);
			keptComponents.TryReplaceComponent(new TestPosition { X = 42f });
			keptComponents.TryAddComponent(new TestHealth2Marker { Value = 7 });
			keptComponents.TryRemoveComponent<TestHealth>();

			store.Capture(2);
			Assert.IsTrue(store.TryGet(1, out var before));
			Assert.IsTrue(store.TryGet(2, out var after));

			Assert.IsTrue(tracker.CollectChanges(before, after));

			var records = Drain(tracker);

			Assert.IsTrue(HasRecord(records, added, EEntityChangeKind.EntitySpawned));
			Assert.IsTrue(HasRecord(records, removedEntity, EEntityChangeKind.EntityDespawned));
			Assert.IsTrue(HasRecord(records, kept, EEntityChangeKind.ComponentChanged, typeof(TestPosition)));
			Assert.IsTrue(HasRecord(records, kept, EEntityChangeKind.ComponentAdded, typeof(TestHealth2Marker)));
			Assert.IsTrue(HasRecord(records, kept, EEntityChangeKind.ComponentRemoved, typeof(TestHealth)));
			Assert.IsFalse(HasRecord(records, kept, EEntityChangeKind.ComponentChanged, typeof(TestHealth)),
				"The removed component must not also report a change");

			// Structural versions follow the diff.
			Assert.IsTrue(tracker.TryGetStructuralVersion(added, out long addedVersion));
			Assert.AreEqual(1, addedVersion);
			Assert.IsFalse(tracker.TryGetStructuralVersion(removedEntity, out _));
			Assert.IsTrue(tracker.TryGetStructuralVersion(kept, out long keptVersion));
			Assert.AreEqual(2, keptVersion,
				"The diff records add(1) + remove(2) for kept; its spawn predates both captures and the value change does not advance");

			// Sequence order is deterministic across repeated diffs.
			Assert.AreEqual(5, records.Count);
			for (int i = 1; i < records.Count; i++)
				Assert.Greater(records[i].Sequence, records[i - 1].Sequence);
		}

		[Test]
		public void SnapshotComparison_UnchangedStateProducesNoRecords()
		{
			using var manager = NewManager();
			var store = new SnapshotRingBuffer(manager);
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.SnapshotComparison);

			SpawnWithPosition(manager, 1f);
			store.Capture(1);
			store.Capture(2);
			Assert.IsTrue(store.TryGet(1, out var before));
			Assert.IsTrue(store.TryGet(2, out var after));

			Assert.IsTrue(tracker.CollectChanges(before, after));
			Assert.AreEqual(0, tracker.PendingChangeCount);
		}

		[Test]
		public void SnapshotComparison_RejectsForeignNullAndMismatchedSnapshots()
		{
			using var manager = NewManager();
			using var other = new ArchECSEntityManager(worldId: 1);
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.SnapshotComparison);

			Assert.IsFalse(tracker.CollectChanges(null, null));

			var otherStore = new SnapshotRingBuffer(other);
			otherStore.Capture(1);
			Assert.IsTrue(otherStore.TryGet(1, out var foreign));

			var localStore = new SnapshotRingBuffer(manager);
			localStore.Capture(1);
			Assert.IsTrue(localStore.TryGet(1, out var local));

			Assert.IsFalse(tracker.CollectChanges(local, foreign));
			Assert.IsFalse(tracker.CollectChanges(foreign, local));
			Assert.IsFalse(tracker.CollectChanges(local, null));
		}

		[Test]
		public void SnapshotComparison_SharedReferenceInstanceIsNotAChange()
		{
			using var manager = NewManager();
			var store = new SnapshotRingBuffer(manager);
			store.AllowSharedComponent(typeof(SharedReferenceComponent));
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.SnapshotComparison);

			var shared = new SharedReferenceComponent { Payload = "same" };
			Assert.IsTrue(manager.TrySpawn(
				new SpawnRequest().WithOverrides(new[] { ComponentOverride.Create(shared) }),
				out var descriptor,
				out _));

			store.Capture(1);
			store.Capture(2);
			Assert.IsTrue(store.TryGet(1, out var before));
			Assert.IsTrue(store.TryGet(2, out var after));

			Assert.IsTrue(tracker.CollectChanges(before, after));
			Assert.AreEqual(0, tracker.PendingChangeCount,
				"The same shared instance on both sides is not a value change");
		}

		#endregion

		#region Structural synchronization

		[Test]
		public void Synchronize_EmptyBaselineRecordsEveryLiveEntityAsSpawned()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);

			var first = SpawnWithPosition(manager, 1f);
			var second = SpawnWithPosition(manager, 2f);

			tracker.SynchronizeStructuralState();

			var records = Drain(tracker);
			Assert.AreEqual(2, records.Count);
			Assert.IsTrue(HasRecord(records, first, EEntityChangeKind.EntitySpawned));
			Assert.IsTrue(HasRecord(records, second, EEntityChangeKind.EntitySpawned));

			Assert.IsTrue(tracker.TryGetStructuralVersion(first, out long version));
			Assert.AreEqual(1, version);

			// A second synchronization without changes produces nothing.
			tracker.SynchronizeStructuralState();
			Assert.AreEqual(0, tracker.PendingChangeCount);
		}

		[Test]
		public void Synchronize_ManagerDespawnIsRecorded()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);

			var reference = SpawnWithPosition(manager, 1f);
			tracker.SynchronizeStructuralState();
			Drain(tracker);

			manager.TryDespawn(reference);
			tracker.SynchronizeStructuralState();

			var records = Drain(tracker);
			Assert.AreEqual(1, records.Count);
			Assert.AreEqual(EEntityChangeKind.EntityDespawned, records[0].Kind);
			Assert.AreEqual(reference, records[0].Entity);
			Assert.IsFalse(tracker.TryGetStructuralVersion(reference, out _));
		}

		[Test]
		public void Synchronize_NativelyDestroyedEntityIsRecordedAsDespawned()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);

			var reference = SpawnWithPosition(manager, 1f);
			tracker.SynchronizeStructuralState();
			Drain(tracker);

			// Destroy the native entity directly through the backend, bypassing
			// the manager: the registration stays but the entity is dead.
			Assert.IsTrue(manager.TryGetEntity(reference, out var descriptor));
			var native = ((ArchECSEntityDescriptor)descriptor).Entity;
			manager.World.Destroy(native);

			tracker.SynchronizeStructuralState();

			var records = Drain(tracker);
			Assert.AreEqual(1, records.Count);
			Assert.AreEqual(EEntityChangeKind.EntityDespawned, records[0].Kind);
			Assert.AreEqual(reference, records[0].Entity);
		}

		[Test]
		public void Synchronize_StasisDespawnAndRespawnRecordLifecycle()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);

			var reference = SpawnWithPosition(manager, 1f);
			tracker.SynchronizeStructuralState();
			Drain(tracker);
			Assert.IsTrue(tracker.TryGetStructuralVersion(reference, out _));

			// Stasis despawn: the native entity dies while the registration and
			// spawn request are retained.
			Assert.IsTrue(manager.TryDespawnToStasis(reference));
			tracker.SynchronizeStructuralState();

			var despawnRecords = Drain(tracker);
			Assert.AreEqual(1, despawnRecords.Count);
			Assert.AreEqual(EEntityChangeKind.EntityDespawned, despawnRecords[0].Kind);
			Assert.AreEqual(reference, despawnRecords[0].Entity);
			Assert.IsFalse(tracker.TryGetStructuralVersion(reference, out _));

			// Respawning under the stasis identity starts a fresh observed lifetime.
			Assert.IsTrue(manager.TryRespawn(reference, out _, out var respawnError));
			tracker.SynchronizeStructuralState();

			var respawnRecords = Drain(tracker);
			Assert.AreEqual(1, respawnRecords.Count);
			Assert.AreEqual(EEntityChangeKind.EntitySpawned, respawnRecords[0].Kind);
			Assert.AreEqual(reference, respawnRecords[0].Entity);
			Assert.IsTrue(tracker.TryGetStructuralVersion(reference, out long version));
			Assert.AreEqual(1, version);
		}

		[Test]
		public void Synchronize_IsPolicyIndependent()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.SystemDeclaredWrites);

			SpawnWithPosition(manager, 1f);
			tracker.SynchronizeStructuralState();

			var records = Drain(tracker);
			Assert.AreEqual(1, records.Count);
			Assert.AreEqual(EEntityChangeKind.EntitySpawned, records[0].Kind);
		}

		[Test]
		public void Synchronize_RecycledSlotRecordsTheNewLifetime()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);

			var first = SpawnWithPosition(manager, 1f);
			tracker.SynchronizeStructuralState();
			Drain(tracker);

			manager.TryDespawn(first);
			tracker.SynchronizeStructuralState();
			Assert.AreEqual(1, Drain(tracker).Count);

			// The slot recycles under a new generation.
			Assert.IsTrue(manager.TrySpawn(
				new SpawnRequest().WithOverrides(new[] { ComponentOverride.Create(new TestPosition { X = 2f }) }),
				out var respawned,
				out _));
			Assert.AreNotEqual(first, respawned.Ref, "A recycled slot carries a new generation");

			tracker.SynchronizeStructuralState();
			var records = Drain(tracker);
			Assert.AreEqual(1, records.Count);
			Assert.AreEqual(EEntityChangeKind.EntitySpawned, records[0].Kind);
			Assert.AreEqual(respawned.Ref, records[0].Entity);

			Assert.IsTrue(tracker.TryGetStructuralVersion(respawned.Ref, out long version));
			Assert.AreEqual(1, version, "A new lifetime starts its own structural version");
			Assert.IsFalse(tracker.TryGetStructuralVersion(first, out _));
		}

		#endregion

		#region Drain / reset / snapshot interaction

		[Test]
		public void DrainChanges_ReturnsSequenceOrderAndClearsTheBuffer()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);

			var reference = SpawnWithPosition(manager, 1f);
			for (int i = 0; i < 5; i++)
				Assert.IsTrue(tracker.RecordComponentChanged<TestPosition>(reference));

			Assert.AreEqual(5, tracker.PendingChangeCount);

			var records = Drain(tracker);
			Assert.AreEqual(5, records.Count);
			for (int i = 1; i < records.Count; i++)
				Assert.Greater(records[i].Sequence, records[i - 1].Sequence);

			Assert.AreEqual(0, tracker.PendingChangeCount);
			Assert.AreEqual(0, Drain(tracker).Count);
		}

		[Test]
		public void PendingBuffer_GrowsWithoutDraining_AsDocumented()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);

			var reference = SpawnWithPosition(manager, 1f);
			for (int i = 0; i < 10; i++)
				tracker.RecordComponentChanged<TestPosition>(reference);

			Assert.AreEqual(10, tracker.PendingChangeCount,
				"The tracker does not cap the buffer; consumers must drain every phase");
		}

		[Test]
		public void Reset_RebasesObservationStateWithoutRepeatingSequences()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);

			var reference = SpawnWithPosition(manager, 1f);
			Assert.IsTrue(tracker.RecordEntitySpawned(reference));
			tracker.RecordComponentChanged<TestPosition>(reference);

			var before = Drain(tracker);
			long lastBefore = before[before.Count - 1].Sequence;

			tracker.Reset();
			Assert.AreEqual(0, tracker.PendingChangeCount);
			Assert.IsFalse(tracker.TryGetStructuralVersion(reference, out _));

			Assert.IsTrue(tracker.RecordComponentChanged<TestPosition>(reference));
			var after = Drain(tracker);
			Assert.AreEqual(1, after.Count);
			Assert.Greater(after[0].Sequence, lastBefore,
				"The sequence never repeats, even across a reset");
		}

		[Test]
		public void RestoreRebasesTracking_PreRestoreRecordsAreNotReplayed()
		{
			using var manager = NewManager();
			var store = new SnapshotRingBuffer(manager);
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);

			var original = SpawnWithPosition(manager, 1f);
			tracker.SynchronizeStructuralState();
			store.Capture(1);

			// Post-capture mutations the tracker observes: the synchronization's
			// spawn record for original, plus the two explicit records.
			var added = SpawnWithPosition(manager, 2f);
			tracker.RecordEntitySpawned(added);
			tracker.RecordComponentChanged<TestPosition>(original);
			Assert.AreEqual(3, tracker.PendingChangeCount);
			Drain(tracker);

			// Restore rolls the world back; the pending records now describe
			// mutations that no longer exist.
			Assert.IsTrue(store.Restore(1));
			tracker.Reset();
			Assert.AreEqual(0, tracker.PendingChangeCount);

			// Re-synchronizing observes the restored state, not the rolled-back mutations.
			tracker.SynchronizeStructuralState();
			var records = Drain(tracker);
			Assert.AreEqual(1, records.Count);
			Assert.AreEqual(EEntityChangeKind.EntitySpawned, records[0].Kind);
			Assert.AreEqual(original, records[0].Entity);
			Assert.IsFalse(manager.HasEntity(added));

			Assert.IsTrue(tracker.TryGetStructuralVersion(original, out long version));
			Assert.AreEqual(1, version);
		}

		[Test]
		public void TrackerPresence_DoesNotAffectSnapshotCaptureAndRestore()
		{
			using var manager = NewManager();
			var store = new SnapshotRingBuffer(manager);
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);

			var reference = SpawnWithPosition(manager, 3f);
			((IEntityWithComponents)(manager.TryGetEntity(reference, out var d) ? d : null))
				.TryAddComponent(new TestHealth { Value = 8 });

			store.Capture(1);
			tracker.SynchronizeStructuralState();
			tracker.RecordComponentChanged<TestPosition>(reference);
			Drain(tracker);

			((IEntityWithComponents)(manager.TryGetEntity(reference, out var d2) ? d2 : null))
				.TryReplaceComponent(new TestPosition { X = 99f });

			Assert.IsTrue(store.Restore(1));

			store.Capture(2);
			Assert.IsTrue(store.TryGet(1, out var firstCapture));
			Assert.IsTrue(store.TryGet(2, out var recapture));
			Assert.IsTrue(firstCapture.StateEquals(recapture),
				"The restored world must match the captured state exactly");

			((IEntityWithComponents)(manager.TryGetEntity(reference, out var d3) ? d3 : null))
				.TryGetComponent(out TestPosition position);
			Assert.AreEqual(3f, position.X);
		}

		[Test]
		public void IdempotentDoubleRecord_ProducesTwoRecordsThatConsumersMayCollapse()
		{
			using var manager = NewManager();
			var tracker = new EntityChangeTracker(manager, EEntityChangeTrackingPolicy.ExplicitRecording);

			var reference = SpawnWithPosition(manager, 1f);
			Assert.IsTrue(tracker.RecordEntitySpawned(reference));
			Drain(tracker);

			// The tracker records what it is told; it does not deduplicate.
			Assert.IsTrue(tracker.RecordComponentChanged<TestPosition>(reference));
			Assert.IsTrue(tracker.RecordComponentChanged<TestPosition>(reference));

			var records = Drain(tracker);
			Assert.AreEqual(2, records.Count);
			Assert.AreEqual(records[0].Entity, records[1].Entity);
			Assert.AreEqual(records[0].Kind, records[1].Kind);
			Assert.AreEqual(records[0].ComponentType, records[1].ComponentType);
			Assert.AreNotEqual(records[0].Sequence, records[1].Sequence);
		}

		#endregion

		/// <summary>Marker component for the failed-replace probe.</summary>
		public struct TestHealth2Marker
		{
			public int Value;
		}

		/// <summary>Reference-type component for the shared-instance probe.</summary>
		public class SharedReferenceComponent
		{
			public string Payload;
		}
	}

	/// <summary>Backend whose descriptors carry no component facet.</summary>
	public class NonComponentNativeEntity
	{
		public bool Alive = true;
	}

	public class NonComponentEntityDescriptor : AEntityDescriptor
	{
		private NonComponentNativeEntity native;

		public void Bind(NonComponentNativeEntity native) => this.native = native;

		public override bool IsAlive => native != null && native.Alive;

		public override object EntityObject => native;
	}

	public class NonComponentEntityManager : AEntityManager
	{
		public NonComponentEntityManager(int worldId = 0) : base(worldId) { }

		protected override bool TryCreateNativeEntity(
			SpawnContext context,
			out object nativeEntity,
			out string reason)
		{
			nativeEntity = new NonComponentNativeEntity();
			reason = null;
			return true;
		}

		protected override void DestroyNativeEntity(object nativeEntity)
		{
			((NonComponentNativeEntity)nativeEntity).Alive = false;
		}

		protected override bool QueryIsAlive(object nativeEntity) =>
			((NonComponentNativeEntity)nativeEntity).Alive;

		protected override AEntityDescriptor CreateDescriptor(SpawnContext context)
		{
			var descriptor = new NonComponentEntityDescriptor();
			descriptor.Bind((NonComponentNativeEntity)context.NativeEntity);
			return descriptor;
		}
	}
}