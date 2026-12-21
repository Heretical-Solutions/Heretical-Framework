using NUnit.Framework;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Snapshots;

namespace HereticalSolutions.Entities.Tests
{
    /// <summary>
    /// Snapshot store behaviour: capture/restore round-trip, respawn-under-original-ref,
    /// component diff overwrite, eviction.
    /// </summary>
    public class SnapshotStoreTests
    {
        private struct Pos { public float X; public float Y; }
        private struct Hp { public int Value; }

        private static ArchECSEntityManager NewManager() => new ArchECSEntityManager(worldId: 0);

        [Test]
        public void SS1_CaptureRestore_RoundTrip()
        {
            using var manager = NewManager();
            var store = new SnapshotRingBuffer(manager, capacity: 8);

            manager.TrySpawn(new SpawnRequest(), out var descriptor, out _);
            var comps = (IEntityWithComponents)descriptor;
            comps.TryAddComponent(new Pos { X = 1, Y = 2 });
            comps.TryAddComponent(new Hp { Value = 10 });

            store.Capture(1);

            // Mutate after capture.
            comps.TryReplaceComponent(new Pos { X = 99, Y = 99 });
            comps.TryReplaceComponent(new Hp { Value = 1 });

            Assert.IsTrue(store.Restore(1));

            var readComps = (IReadOnlyEntityWithComponents)descriptor;
            Assert.IsTrue(readComps.TryGetComponent<Pos>(out var pos));
            Assert.AreEqual(1, pos.X);
            Assert.AreEqual(2, pos.Y);
            Assert.IsTrue(readComps.TryGetComponent<Hp>(out var hp));
            Assert.AreEqual(10, hp.Value);
        }

        [Test]
        public void SS2_Restore_RespawnsDespawnedEntityUnderOriginalRef()
        {
            using var manager = NewManager();
            var store = new SnapshotRingBuffer(manager, capacity: 8);

            manager.TrySpawn(new SpawnRequest(), out var descriptor, out _);
            var originalRef = descriptor.Ref;
            ((IEntityWithComponents)descriptor).TryAddComponent(new Pos { X = 5, Y = 6 });

            store.Capture(1);

            // Despawn after capture.
            Assert.IsTrue(manager.TryDespawn(originalRef));
            Assert.IsFalse(manager.HasEntity(originalRef));

            // Restore must respawn under the SAME ref (id + generation).
            Assert.IsTrue(store.Restore(1));
            Assert.IsTrue(manager.HasEntity(originalRef), "Rollback must respawn the entity under its original ref");

            manager.TryGetEntity(originalRef, out var restored);
            Assert.IsTrue(((IReadOnlyEntityWithComponents)restored).TryGetComponent<Pos>(out var pos));
            Assert.AreEqual(5, pos.X);
        }

        [Test]
        public void SS3_Restore_DespawnsEntityCreatedAfterCapture()
        {
            using var manager = NewManager();
            var store = new SnapshotRingBuffer(manager, capacity: 8);

            manager.TrySpawn(new SpawnRequest(), out var first, out _);
            store.Capture(1);

            manager.TrySpawn(new SpawnRequest(), out var second, out _);
            Assert.IsTrue(manager.HasEntity(second.Ref));

            store.Restore(1);

            Assert.IsTrue(manager.HasEntity(first.Ref), "Pre-existing entity must survive rollback");
            Assert.IsFalse(manager.HasEntity(second.Ref), "Entity spawned after the snapshot must be rolled back");
        }

        [Test]
        public void SS4_Restore_RemovesComponentAddedAfterCapture()
        {
            using var manager = NewManager();
            var store = new SnapshotRingBuffer(manager, capacity: 8);

            manager.TrySpawn(new SpawnRequest(), out var descriptor, out _);
            var comps = (IEntityWithComponents)descriptor;
            comps.TryAddComponent(new Pos { X = 1, Y = 1 });

            store.Capture(1);

            comps.TryAddComponent(new Hp { Value = 50 }); // added after capture
            Assert.IsTrue(comps.HasComponent<Hp>());

            store.Restore(1);

            Assert.IsFalse(comps.HasComponent<Hp>(), "Component added after capture must be removed on rollback");
            Assert.IsTrue(comps.HasComponent<Pos>());
        }

        [Test]
        public void SS5_Eviction_RespectsCapacity()
        {
            using var manager = NewManager();
            var store = new SnapshotRingBuffer(manager, capacity: 3);

            for (uint t = 1; t <= 5; t++)
                store.Capture(t);

            Assert.IsFalse(store.TryGet(1, out _), "Oldest snapshots must be evicted past capacity");
            Assert.IsFalse(store.TryGet(2, out _));
            Assert.IsTrue(store.TryGet(3, out _));
            Assert.IsTrue(store.TryGet(5, out _));
            Assert.AreEqual(3u, store.OldestTick);
            Assert.AreEqual(5u, store.NewestTick);
        }

        [Test]
        public void SS6_Snapshot_StateEquals_DetectsMutation()
        {
            using var manager = NewManager();
            var store = new SnapshotRingBuffer(manager, capacity: 8);

            manager.TrySpawn(new SpawnRequest(), out var descriptor, out _);
            ((IEntityWithComponents)descriptor).TryAddComponent(new Pos { X = 7, Y = 8 });

            store.Capture(1);
            Assert.IsTrue(store.TryGet(1, out var snapA));

            // Mutate and capture a second snapshot.
            ((IEntityWithComponents)descriptor).TryReplaceComponent(new Pos { X = 100, Y = 100 });
            store.Capture(2);
            Assert.IsTrue(store.TryGet(2, out var snapB));

            Assert.IsFalse(snapA.StateEquals(snapB), "Snapshots of mutated state must differ");

            // Restore tick 1 and capture again — must equal the original tick-1 snapshot.
            store.Restore(1);
            store.Capture(3);
            Assert.IsTrue(store.TryGet(3, out var snapC));
            Assert.IsTrue(snapA.StateEquals(snapC), "Restored state must match the original snapshot");
        }
    }
}