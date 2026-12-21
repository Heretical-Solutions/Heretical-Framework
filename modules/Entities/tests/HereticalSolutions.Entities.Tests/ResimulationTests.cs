using NUnit.Framework;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Snapshots;

namespace HereticalSolutions.Entities.Tests
{
    /// <summary>
    /// Rollback + resimulation determinism: run a deterministic sim,
    /// roll back to an earlier tick, re-feed the same inputs, and verify the end state
    /// is identical to the original run.
    ///
    /// Protocol note (contract correction): the previously merged RS1
    /// captured each tick's snapshot BEFORE applying that tick's input, replayed
    /// to a tick whose inputs were never recorded, and asserted the mismatched
    /// result (original counter 45, replayed 42) as "reproduces the same state".
    /// That preserved an untruthful contract. The corrected protocol follows the
    /// defined replay contract: apply the tick's inputs, step, then
    /// RecordTick(t, input) records the input and captures the end-of-tick
    /// snapshot; Resimulate(S, N) replays the half-open interval (S, N]. The
    /// end-state equality is now exact.
    /// </summary>
    public class ResimulationTests
    {
        // A deterministic counter entity driven by integer inputs.
        private struct Counter { public int Value; }

        private ArchECSEntityManager _manager;
        private SnapshotRingBuffer _snapshots;
        private TickHistoryRing<int> _inputs;
        private ResimulationDriver<int> _driver;
        private EntityRef _counterRef;

        private int ReadCounter()
        {
            if (_manager.TryGetEntity(_counterRef, out var d)
                && d is IReadOnlyEntityWithComponents c
                && c.TryGetComponent<Counter>(out var counter))
                return counter.Value;
            return -1;
        }

        private void ApplyInput(uint tick, int delta)
        {
            if (_manager.TryGetEntity(_counterRef, out var d)
                && d is IEntityWithComponents c
                && c.TryGetComponent<Counter>(out var counter))
            {
                c.TryReplaceComponent(new Counter { Value = counter.Value + delta });
            }
        }

        private void Setup()
        {
            _manager = new ArchECSEntityManager(worldId: 0);
            _snapshots = new SnapshotRingBuffer(_manager, capacity: 32);
            _inputs = new TickHistoryRing<int>(capacity: 32);

            _manager.TrySpawn(new SpawnRequest(), out var descriptor, out _);
            _counterRef = descriptor.Ref;
            ((IEntityWithComponents)descriptor).TryAddComponent(new Counter { Value = 0 });

            _driver = new ResimulationDriver<int>(
                _snapshots,
                _inputs,
                applyInput: ApplyInput,
                fixedTickGraph: _ => { /* deterministic step: no extra work per tick */ });
        }

        [Test]
        public void RS1_Resimulate_ReproducesOriginalEndState()
        {
            Setup();

            // Original run, per-tick protocol: apply input t, then
            // RecordTick(t, t) records the input for replay and captures the
            // end-of-tick snapshot.
            for (uint t = 0; t < 10; t++)
            {
                ApplyInput(t, (int)t);
                _driver.RecordTick(t, (int)t);
            }

            int originalValue = ReadCounter();
            Assert.AreEqual(45, originalValue); // 0+1+2+...+9

            // Roll back to end-of-tick 3 (state 0+1+2+3 = 6) and replay the
            // half-open interval (3, 9]: inputs 4..9, one graph step per tick.
            // Input 3 is not replayed — it is already in snapshot 3.
            Assert.IsTrue(_driver.Resimulate(fromTick: 3, toTick: 9));

            int resimValue = ReadCounter();
            Assert.AreEqual(45, resimValue,
                "Replay over the exact input interval must reproduce the control end state");
        }

        [Test]
        public void RS2_Resimulate_ReturnsFalseWhenSnapshotEvicted()
        {
            Setup();

            var tinyStore = new SnapshotRingBuffer(_manager, capacity: 2);
            var driver = new ResimulationDriver<int>(tinyStore, _inputs, ApplyInput, _ => { });

            tinyStore.Capture(1);
            tinyStore.Capture(2);
            tinyStore.Capture(3); // evicts tick 1

            Assert.IsFalse(driver.Resimulate(fromTick: 1, toTick: 3),
                "Resimulation must fail loudly when the snapshot was evicted");
        }

        [Test]
        public void RS3_TickHistory_RecordsAndPrunes()
        {
            var history = new TickHistoryRing<string>(capacity: 3);
            history.Record(1, "a");
            history.Record(1, "b");
            history.Record(2, "c");

            Assert.AreEqual(2, history.Get(1).Count);
            Assert.AreEqual("a", history.Get(1)[0]);
            Assert.AreEqual(1, history.Get(2).Count);

            history.Prune(2);
            Assert.AreEqual(0, history.Get(1).Count, "Pruned ticks must be gone");
            Assert.AreEqual(1, history.Get(2).Count);
        }
    }
}
