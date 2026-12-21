using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Snapshots;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Change-driven bridge synchronization: change records feed the
	/// bridge without replacing it. The full-copy Sync path stays the declared
	/// fallback and initial-sync semantics; change-driven updates are additive
	/// and converge to authority truth. Adversarial cases: stale records after
	/// slot recycling, natively destroyed authorities, foreign/world-agnostic
	/// records, marker loss, unmirrored types, double records, reentrancy, and
	/// foreign trackers.
	/// </summary>
	public class WorldBridgeChangeSyncTests
	{
		private static ArchECSEntityManager NewSimulation()
		{
			return new ArchECSEntityManager(worldId: 0);
		}

		private static ArchECSEntityManager NewProjection()
		{
			return new ArchECSEntityManager(worldId: 1);
		}

		private static EntityRef SpawnAuthority(
			ArchECSEntityManager simulation,
			params ComponentOverride[] overrides)
		{
			var request = new SpawnRequest();
			if (overrides.Length > 0)
				request = request.WithOverrides(new List<ComponentOverride>(overrides));

			Assert.IsTrue(simulation.TrySpawn(request, out var descriptor, out var error),
				$"Spawn failed: {error}");
			return descriptor.Ref;
		}

		private static IEntityWithComponents ComponentsOf(ArchECSEntityManager manager, EntityRef reference)
		{
			Assert.IsTrue(manager.TryGetEntity(reference, out var descriptor));
			return (IEntityWithComponents)descriptor;
		}

		private static EntityChangeTracker NewExplicitTracker(ArchECSEntityManager simulation)
		{
			return new EntityChangeTracker(simulation, EEntityChangeTrackingPolicy.ExplicitRecording);
		}

		private static EntityChangeTracker NewWrapperTracker(ArchECSEntityManager simulation)
		{
			return new EntityChangeTracker(simulation, EEntityChangeTrackingPolicy.SystemDeclaredWrites);
		}

		[Test]
		public void ChangeSync_SpawnRecord_ProjectsWithFullCopy()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition), typeof(TestHealth) });
			var tracker = NewExplicitTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 3, Y = 4 }),
				ComponentOverride.Create(new TestHealth { Value = 50 }));

			Assert.IsTrue(tracker.RecordEntitySpawned(authority));
			bridge.SyncChanges(tracker);

			Assert.IsTrue(bridge.TryGetProjection(authority, out var projection));
			Assert.IsTrue(render.HasEntity(projection));

			var projectionComponents = ComponentsOf(render, projection);
			Assert.IsTrue(projectionComponents.TryGetComponent(out TestPosition position));
			Assert.AreEqual(3f, position.X);
			Assert.AreEqual(4f, position.Y);
			Assert.IsTrue(projectionComponents.TryGetComponent(out TestHealth health));
			Assert.AreEqual(50, health.Value);
		}

		[Test]
		public void ChangeSync_ComponentChangeRecord_CopiesCurrentValue()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition), typeof(TestHealth) });
			var tracker = NewWrapperTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 1, Y = 1 }),
				ComponentOverride.Create(new TestHealth { Value = 10 }));

			bridge.Sync();

			Assert.IsTrue(tracker.TryGetTrackedEntity(authority, out var tracked));
			Assert.IsTrue(tracked.TryReplaceComponent(new TestPosition { X = 77, Y = 88 }));

			bridge.SyncChanges(tracker);

			Assert.IsTrue(bridge.TryGetProjection(authority, out var projection));
			var projectionComponents = ComponentsOf(render, projection);
			Assert.IsTrue(projectionComponents.TryGetComponent(out TestPosition position));
			Assert.AreEqual(77f, position.X);
			Assert.AreEqual(88f, position.Y);
			Assert.IsTrue(projectionComponents.TryGetComponent(out TestHealth health));
			Assert.AreEqual(10, health.Value, "The unrecorded component keeps its projected value");
		}

		[Test]
		public void ChangeSync_ComponentAddedRecord_AddsToProjection()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition), typeof(TestHealth) });
			var tracker = NewWrapperTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 1 }));

			bridge.Sync();
			Assert.IsFalse(ComponentsOf(render, bridge.Projections[authority]).HasComponent<TestHealth>());

			Assert.IsTrue(tracker.TryGetTrackedEntity(authority, out var tracked));
			Assert.IsTrue(tracked.TryAddComponent(new TestHealth { Value = 21 }));

			bridge.SyncChanges(tracker);

			var projectionComponents = ComponentsOf(render, bridge.Projections[authority]);
			Assert.IsTrue(projectionComponents.TryGetComponent(out TestHealth health));
			Assert.AreEqual(21, health.Value);
		}

		[Test]
		public void ChangeSync_ComponentRemovedRecord_RemovesFromProjection()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition), typeof(TestHealth) });
			var tracker = NewWrapperTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 1 }),
				ComponentOverride.Create(new TestHealth { Value = 5 }));

			bridge.Sync();

			Assert.IsTrue(tracker.TryGetTrackedEntity(authority, out var tracked));
			Assert.IsTrue(tracked.TryRemoveComponent<TestHealth>());

			bridge.SyncChanges(tracker);

			Assert.IsFalse(ComponentsOf(render, bridge.Projections[authority]).HasComponent<TestHealth>());
			Assert.IsTrue(ComponentsOf(render, bridge.Projections[authority]).HasComponent<TestPosition>());
		}

		[Test]
		public void ChangeSync_DespawnRecord_RemovesProjection()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition) });
			var tracker = NewExplicitTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 1 }));

			Assert.IsTrue(tracker.RecordEntitySpawned(authority));
			bridge.SyncChanges(tracker);
			Assert.IsTrue(bridge.TryGetProjection(authority, out var projection));

			simulation.TryDespawn(authority);
			Assert.IsTrue(tracker.RecordEntityDespawned(authority));
			bridge.SyncChanges(tracker);

			Assert.IsFalse(render.HasEntity(projection));
			Assert.AreEqual(0, bridge.Projections.Count);
		}

		[Test]
		public void ChangeSync_UnmirroredComponent_IsIgnored()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition) });
			var tracker = NewWrapperTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 1 }),
				ComponentOverride.Create(new TestHealth { Value = 2 }));

			bridge.Sync();

			Assert.IsTrue(tracker.TryGetTrackedEntity(authority, out var tracked));
			Assert.IsTrue(tracked.TryReplaceComponent(new TestHealth { Value = 3 }));

			bridge.SyncChanges(tracker);

			var projectionComponents = ComponentsOf(render, bridge.Projections[authority]);
			Assert.IsFalse(projectionComponents.HasComponent<TestHealth>(),
				"A record for a component the bridge does not mirror changes nothing");
			Assert.IsTrue(projectionComponents.HasComponent<TestPosition>());
		}

		[Test]
		public void ChangeSync_WorldAgnosticRecord_IsIgnored()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition) });
			var tracker = NewExplicitTracker(simulation);

			var agnostic = new EntityRef(5, 0, -1);
			Assert.IsTrue(tracker.RecordEntityDespawned(agnostic));

			bridge.SyncChanges(tracker);

			Assert.AreEqual(0, bridge.Projections.Count,
				"A world-agnostic record never maps and changes nothing");
		}

		[Test]
		public void ChangeSync_StaleRecordAfterRecycle_DoesNotResurrect()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition) });
			var tracker = NewExplicitTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 1 }));

			Assert.IsTrue(tracker.RecordEntitySpawned(authority));
			bridge.SyncChanges(tracker);
			Assert.IsTrue(bridge.TryGetProjection(authority, out var staleProjection));

			// Record a change while the authority is alive, then recycle the slot.
			Assert.IsTrue(tracker.RecordComponentChanged<TestPosition>(authority));
			simulation.TryDespawn(authority);

			Assert.IsTrue(simulation.TrySpawn(
				new SpawnRequest().WithOverrides(new List<ComponentOverride> {
					ComponentOverride.Create(new TestPosition { X = 2 }),
				}),
				out var replacement,
				out _));
			Assert.AreNotEqual(authority, replacement.Ref);

			// The stale change record names the dead generation: cleanup removes
			// the old projection and the record is skipped, never resurrecting it.
			bridge.SyncChanges(tracker);

			Assert.IsFalse(render.HasEntity(staleProjection));
			Assert.AreEqual(0, bridge.Projections.Count);
			Assert.IsFalse(bridge.TryGetProjection(replacement.Ref, out _),
				"The replacement entity has no records of its own yet");
		}

		[Test]
		public void ChangeSync_MarkerLoss_DestroysProjection()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(
				simulation, render, new[] { typeof(TestPosition) }, typeof(TestMarker));
			var tracker = NewWrapperTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 1 }),
				ComponentOverride.Create(new TestMarker { Serial = 1 }));

			bridge.Sync();
			Assert.IsTrue(bridge.TryGetProjection(authority, out var projection));

			ComponentsOf(simulation, authority).TryRemoveComponent<TestMarker>();

			Assert.IsTrue(tracker.TryGetTrackedEntity(authority, out var tracked));
			Assert.IsTrue(tracked.TryReplaceComponent(new TestPosition { X = 2 }));

			bridge.SyncChanges(tracker);

			Assert.IsFalse(render.HasEntity(projection),
				"Marker loss destroys the projection, identical to the full-copy policy");
			Assert.AreEqual(0, bridge.Projections.Count);
		}

		[Test]
		public void ChangeSync_CleanupPass_ReapsUnrecordedDespawns()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition) });
			var tracker = NewExplicitTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 1 }));

			bridge.Sync();
			Assert.IsTrue(bridge.TryGetProjection(authority, out var projection));

			// Despawn without any record: the cleanup pass inside SyncChanges
			// still reaps the projection.
			simulation.TryDespawn(authority);
			bridge.SyncChanges(tracker);

			Assert.IsFalse(render.HasEntity(projection));
			Assert.AreEqual(0, bridge.Projections.Count);
		}

		[Test]
		public void ChangeSync_NativelyDestroyedAuthority_RecordIgnored()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition) });
			var tracker = NewExplicitTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 1 }));

			bridge.Sync();
			Assert.IsTrue(bridge.TryGetProjection(authority, out var projection));

			Assert.IsTrue(tracker.RecordComponentChanged<TestPosition>(authority));

			// Destroy the native entity directly through the backend.
			Assert.IsTrue(simulation.TryGetEntity(authority, out var descriptor));
			simulation.World.Destroy(((ArchECSEntityDescriptor)descriptor).Entity);

			bridge.SyncChanges(tracker);

			Assert.IsFalse(render.HasEntity(projection),
				"The cleanup pass reaps the projection of a natively destroyed authority");
			Assert.AreEqual(0, bridge.Projections.Count);
		}

		[Test]
		public void ChangeSync_ParityWithFullSync_AfterWrapperWrites()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition), typeof(TestHealth) });
			var tracker = NewWrapperTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 1, Y = 2 }),
				ComponentOverride.Create(new TestHealth { Value = 3 }));

			bridge.Sync();

			Assert.IsTrue(tracker.TryGetTrackedEntity(authority, out var tracked));
			Assert.IsTrue(tracked.TryReplaceComponent(new TestPosition { X = 10, Y = 20 }));
			Assert.IsTrue(tracked.TryReplaceComponent(new TestHealth { Value = 30 }));
			Assert.IsTrue(tracked.TryAddComponent(new TestMarker { Serial = 9 }));

			bridge.SyncChanges(tracker);

			// Change-driven state must equal what a full Sync would produce.
			var authorityComponents = ComponentsOf(simulation, authority);
			var projectionComponents = ComponentsOf(render, bridge.Projections[authority]);

			Assert.IsTrue(authorityComponents.TryGetComponent(out TestPosition sourcePosition));
			Assert.IsTrue(projectionComponents.TryGetComponent(out TestPosition projectedPosition));
			Assert.AreEqual(sourcePosition.X, projectedPosition.X);
			Assert.AreEqual(sourcePosition.Y, projectedPosition.Y);

			Assert.IsTrue(authorityComponents.TryGetComponent(out TestHealth sourceHealth));
			Assert.IsTrue(projectionComponents.TryGetComponent(out TestHealth projectedHealth));
			Assert.AreEqual(sourceHealth.Value, projectedHealth.Value);

			// The full-copy path produces the identical projection state.
			bridge.Sync();
			Assert.IsTrue(projectionComponents.TryGetComponent(out TestPosition resyncedPosition));
			Assert.AreEqual(sourcePosition.X, resyncedPosition.X);
			Assert.AreEqual(sourcePosition.Y, resyncedPosition.Y);
		}

		[Test]
		public void ChangeSync_DoubleRecord_ConvergesIdempotently()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition) });
			var tracker = NewExplicitTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 5 }));

			bridge.Sync();

			Assert.IsTrue(tracker.RecordComponentChanged<TestPosition>(authority));
			Assert.IsTrue(tracker.RecordComponentChanged<TestPosition>(authority));

			bridge.SyncChanges(tracker);

			Assert.IsTrue(bridge.TryGetProjection(authority, out var projection));
			Assert.IsTrue(ComponentsOf(render, projection).TryGetComponent(out TestPosition position));
			Assert.AreEqual(5f, position.X,
				"Two records of one change converge to the same state as one");
		}

		[Test]
		public void ChangeSync_ChangedRecordForComponentRemovedSinceRecord_ConvergesToTruth()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition), typeof(TestHealth) });
			var tracker = NewExplicitTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 1 }),
				ComponentOverride.Create(new TestHealth { Value = 5 }));

			bridge.Sync();

			Assert.IsTrue(tracker.RecordComponentChanged<TestHealth>(authority));

			// The component is removed from the authority before the record is applied.
			ComponentsOf(simulation, authority).TryRemoveComponent<TestHealth>();

			bridge.SyncChanges(tracker);

			Assert.IsFalse(ComponentsOf(render, bridge.Projections[authority]).HasComponent<TestHealth>(),
				"The bridge re-reads current values and converges to authority truth");
		}

		[Test]
		public void ChangeSync_UnprojectedAuthority_ChangedRecord_ProjectsWithFullCopy()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition), typeof(TestHealth) });
			var tracker = NewExplicitTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 6 }),
				ComponentOverride.Create(new TestHealth { Value = 7 }));

			// No Sync ever ran: the bridge has not projected this authority.
			Assert.IsTrue(tracker.RecordComponentChanged<TestPosition>(authority));

			bridge.SyncChanges(tracker);

			Assert.IsTrue(bridge.TryGetProjection(authority, out var projection));
			var projectionComponents = ComponentsOf(render, projection);
			Assert.IsTrue(projectionComponents.TryGetComponent(out TestPosition position));
			Assert.AreEqual(6f, position.X);
			Assert.IsTrue(projectionComponents.TryGetComponent(out TestHealth health),
				"The initial-sync copy for a newly projected authority carries every mirrored component");
			Assert.AreEqual(7, health.Value);
		}

		[Test]
		public void ChangeSync_DrainConsumesRecords_SecondPassIsNoOp()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition) });
			var tracker = NewExplicitTracker(simulation);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 1 }));

			bridge.Sync();
			Assert.IsTrue(tracker.RecordComponentChanged<TestPosition>(authority));

			bridge.SyncChanges(tracker);
			Assert.AreEqual(0, tracker.PendingChangeCount);

			ComponentsOf(render, bridge.Projections[authority]).TryGetComponent(out TestPosition first);

			bridge.SyncChanges(tracker);
			ComponentsOf(render, bridge.Projections[authority]).TryGetComponent(out TestPosition second);

			Assert.AreEqual(first.X, second.X);
			Assert.AreEqual(first.Y, second.Y);
		}

		[Test]
		public void ChangeSync_ForeignTrackerManager_Throws()
		{
			using var simulation = NewSimulation();
			using var other = new ArchECSEntityManager(worldId: 2);
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition) });
			var tracker = new EntityChangeTracker(other, EEntityChangeTrackingPolicy.ExplicitRecording);

			var exception = Assert.Throws<InvalidOperationException>(
				() => bridge.SyncChanges(tracker));
			Assert.That(exception.Message, Does.Contain("different manager"));
		}

		[Test]
		public void ChangeSync_NullTracker_Throws()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition) });

			Assert.Throws<ArgumentNullException>(() => bridge.SyncChanges(null));
		}

		[Test]
		public void ChangeSync_Reentrancy_Throws_AndBridgeRemainsUsable()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition) });
			var tracker = NewExplicitTracker(simulation);

			bool reentered = false;
			render.AddPostSpawnHandler(new ChangeSyncReentrancyProbe(() =>
			{
				if (!reentered)
				{
					reentered = true;
					bridge.SyncChanges(tracker);
				}
			}));

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 1 }));

			Assert.IsTrue(tracker.RecordEntitySpawned(authority));

			var exception = Assert.Throws<InvalidOperationException>(
				() => bridge.SyncChanges(tracker),
				"A reentrant SyncChanges during a pass must throw");
			Assert.That(exception.Message, Does.Contain("reentrant"));
			Assert.IsTrue(reentered);
			Assert.AreEqual(0, bridge.Projections.Count,
				"The interrupted pass must leave no mapping behind");

			// The drained records were consumed unapplied: the full-copy path
			// resynchronizes, and the bridge stays usable.
			bridge.Sync();
			Assert.IsTrue(bridge.TryGetProjection(authority, out var projection));
			Assert.IsTrue(render.HasEntity(projection));
		}

		[Test]
		public void ChangeSync_SnapshotPolicy_DiffFeedsBridge()
		{
			using var simulation = NewSimulation();
			using var render = NewProjection();
			var bridge = new WorldBridge(simulation, render, new[] { typeof(TestPosition), typeof(TestHealth) });
			var store = new SnapshotRingBuffer(simulation);
			var tracker = new EntityChangeTracker(simulation, EEntityChangeTrackingPolicy.SnapshotComparison);

			var authority = SpawnAuthority(simulation,
				ComponentOverride.Create(new TestPosition { X = 1, Y = 2 }),
				ComponentOverride.Create(new TestHealth { Value = 3 }));

			store.Capture(1);

			ComponentsOf(simulation, authority).TryReplaceComponent(new TestPosition { X = 9, Y = 8 });
			ComponentsOf(simulation, authority).TryAddComponent(new TestMarker { Serial = 4 });

			store.Capture(2);
			Assert.IsTrue(store.TryGet(1, out var before));
			Assert.IsTrue(store.TryGet(2, out var after));
			Assert.IsTrue(tracker.CollectChanges(before, after));

			bridge.SyncChanges(tracker);

			Assert.IsTrue(bridge.TryGetProjection(authority, out var projection),
				"The diff's structural records drive projection lifecycle");
			var projectionComponents = ComponentsOf(render, projection);
			Assert.IsTrue(projectionComponents.TryGetComponent(out TestPosition position));
			Assert.AreEqual(9f, position.X);
			Assert.AreEqual(8f, position.Y);
			Assert.IsTrue(projectionComponents.TryGetComponent(out TestHealth health));
			Assert.AreEqual(3, health.Value);
			Assert.IsFalse(projectionComponents.HasComponent<TestMarker>(),
				"The unmirrored component from the diff is ignored");
		}

		private sealed class ChangeSyncReentrancyProbe : IPostSpawnHandler
		{
			private readonly Action onSpawn;

			public ChangeSyncReentrancyProbe(Action onSpawn)
			{
				this.onSpawn = onSpawn;
			}

			public void OnPostSpawn(SpawnContext context) => onSpawn();
		}
	}
}