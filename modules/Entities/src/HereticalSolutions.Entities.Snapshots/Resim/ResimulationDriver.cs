using System;
using System.Threading;

namespace HereticalSolutions.Entities.Snapshots
{
    /// <summary>
    /// Orchestrates rollback + resimulation over one entity manager: restore the
    /// world to the snapshot at tick S, then re-feed the recorded inputs for the
    /// half-open interval (S, N] — ticks S+1..N — through the supplied
    /// fixed-timestep graph, fast-forwarding without view/IO stages.
    ///
    /// Replay contract (defined precisely):
    ///
    /// - The snapshot at tick S represents the state at the END of tick S: the
    ///   game applies tick S's inputs, steps the fixed graph, then calls
    ///   <see cref="RecordTick"/> for tick S (which records the inputs and
    ///   captures the end-of-tick state).
    /// - <see cref="Resimulate"/> restores snapshot S and, for each tick
    ///   t in S+1..N, applies every input recorded for t in record order and
    ///   then steps the fixed graph once. The inputs for tick S are NOT
    ///   replayed — they are already reflected in snapshot S. The result is the
    ///   state at the end of tick N, i.e. exactly what a snapshot at N would
    ///   capture on the uninterrupted run.
    /// - An empty interval (S == N) is a restore only: no inputs are applied and
    ///   the graph is not stepped.
    /// - Resimulation fails honestly when required history is unavailable:
    ///   false when snapshot S was evicted, false when an input-history tick in
    ///   the replay interval was evicted, and false when the input history is
    ///   empty over a non-empty interval (a replay that applies zero inputs
    ///   would silently diverge from the control run). Ticks inside the window
    ///   that were never recorded legitimately contribute no inputs. A target
    ///   tick below the snapshot tick is a programmer error and throws.
    /// - Late input recording is rejected by the history ring itself
    ///   (<see cref="ITickHistory{TPayload}.Record"/>), so late commands cannot
    ///   enter a replay window.
    /// - The replay interval is defined across the full unsigned tick range:
    ///   toTick at <see cref="uint.MaxValue"/> terminates correctly, and an
    ///   interval of S == N == uint.MaxValue is the documented restore-only
    ///   empty interval.
    ///
    /// Determinism boundary: this driver captures and replays entity component
    /// state and input payloads only. RNG state, event queues, and
    /// system-internal state are outside the captured state; deterministic
    /// replay additionally requires the game-code contract — fixed timestep,
    /// deterministic math and physics, stable entity/iteration ordering, seeded
    /// RNG only.
    /// </summary>
    public sealed class ResimulationDriver<TInput>
    {
        private readonly ISnapshotStore _snapshots;
        private readonly ITickHistory<TInput> _inputHistory;
        private readonly Action<uint, TInput> _applyInput;
        private readonly Action<CancellationToken> _fixedTickGraph;

        public ResimulationDriver(
            ISnapshotStore snapshots,
            ITickHistory<TInput> inputHistory,
            Action<uint, TInput> applyInput,
            Action<CancellationToken> fixedTickGraph)
        {
            _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));
            _inputHistory = inputHistory ?? throw new ArgumentNullException(nameof(inputHistory));
            _applyInput = applyInput ?? throw new ArgumentNullException(nameof(applyInput));
            _fixedTickGraph = fixedTickGraph ?? throw new ArgumentNullException(nameof(fixedTickGraph));
        }

        /// <summary>
        /// Roll back to the snapshot at <paramref name="fromTick"/> and
        /// resimulate forward to <paramref name="toTick"/> inclusive: the
        /// half-open input interval (fromTick, toTick] is replayed, one fixed
        /// graph step per tick. The replay loop is defined across the full
        /// unsigned tick range, so <paramref name="toTick"/> at
        /// <see cref="uint.MaxValue"/> terminates correctly. Returns false when
        /// the snapshot or the required input history is unavailable — including
        /// an empty input history over a non-empty interval, where the replay
        /// would apply zero inputs and silently diverge from the control run —
        /// and throws when <paramref name="toTick"/> precedes
        /// <paramref name="fromTick"/>.
        /// </summary>
        public bool Resimulate(uint fromTick, uint toTick, CancellationToken ct = default)
        {
            if (toTick < fromTick)
                throw new ArgumentException(
                    $"Resimulation target tick {toTick} precedes snapshot tick {fromTick}.",
                    nameof(toTick));

            // An empty input history over a non-empty interval would apply zero
            // inputs and silently diverge from the control run — fail honestly
            // instead of replaying a shortened input stream. An empty interval
            // (fromTick == toTick) is a restore only and needs no inputs.
            if (toTick > fromTick && _inputHistory.IsEmpty)
                return false;

            // Input-history retention window: every replayed tick (fromTick+1
            // ..toTick) must sit at or above the oldest retained input tick.
            // A replayed tick below the window had its inputs evicted, so the
            // replay cannot be trusted — fail honestly instead of silently
            // replaying a shortened input stream.
            uint oldestInputTick = _inputHistory.OldestTick;
            if (oldestInputTick > 0 && fromTick < uint.MaxValue && fromTick + 1 < oldestInputTick)
                return false;

            if (!_snapshots.Restore(fromTick))
                return false; // snapshot evicted — caller should widen the ring or re-sync

            // Iterate in the wider unsigned type: a uint counter would wrap at
            // uint.MaxValue and loop forever, breaking the documented
            // empty-interval rule at fromTick == toTick == uint.MaxValue.
            for (ulong tick = (ulong)fromTick + 1UL; tick <= (ulong)toTick; tick++)
            {
                ct.ThrowIfCancellationRequested();

                // Re-feed the inputs recorded for this tick, in record order.
                var inputs = _inputHistory.Get((uint)tick);
                for (int i = 0; i < inputs.Count; i++)
                    _applyInput((uint)tick, inputs[i]);

                // Advance the fixed-step simulation one tick.
                _fixedTickGraph(ct);
            }

            return true;
        }

        /// <summary>
        /// Standard per-tick bookkeeping: records the given inputs for
        /// <paramref name="tick"/> in the input history (in order), then
        /// captures the snapshot at that tick. The driver never applies inputs
        /// itself — call this AFTER the tick's inputs have been applied and the
        /// fixed graph has stepped, so the captured snapshot represents the
        /// end-of-tick state the replay contract expects. Zero inputs means a
        /// capture-only bookkeeping call for a tick with no recorded input.
        /// </summary>
        public void RecordTick(uint tick, params TInput[] inputs)
        {
            for (int i = 0; i < inputs.Length; i++)
                _inputHistory.Record(tick, inputs[i]);

            _snapshots.Capture(tick);
        }
    }
}
