using System.Collections.Generic;

namespace HereticalSolutions.Entities.Snapshots
{
    /// <summary>
    /// Ring buffer of per-tick input payloads retained for rollback/resimulation.
    /// Generic over the input payload type so the snapshot module stays independent of
    /// the networking input buffer; games can record their own richer input structs.
    ///
    /// Declared contract:
    ///
    /// - Inputs are recorded in non-decreasing tick order. Recording a payload
    ///   for a tick older than the oldest retained tick is a late record and is
    ///   rejected — evicted history cannot be resurrected, and late commands
    ///   must not corrupt a future replay window.
    /// - Multiple payloads per tick are kept in record order and replayed in
    ///   that order.
    /// - <see cref="Get"/> returns the retained payloads for a tick, or an
    ///   empty list when the tick is inside the retention window but never
    ///   recorded (a legitimate no-input tick). A tick below the retention
    ///   window has lost its history: replay over such a tick cannot be
    ///   trusted, which is why resimulation checks the window before replaying.
    /// - RNG state, event queues, and system-internal state are outside this
    ///   history; deterministic replay additionally requires the game's own
    ///   determinism preconditions (seeded RNG, stable ordering).
    /// </summary>
    public interface ITickHistory<TPayload>
    {
        int Capacity { get; }
        uint OldestTick { get; }
        uint NewestTick { get; }

        /// <summary>
        /// True when the ring retains no payloads — never recorded, cleared, or
        /// everything pruned. Resimulation over a non-empty tick interval with
        /// empty history fails honestly rather than applying zero inputs and
        /// silently diverging from the control run.
        /// </summary>
        bool IsEmpty { get; }

        /// <summary>
        /// Record a payload for a tick. Multiple payloads per tick are kept in
        /// order. Ticks must be recorded in non-decreasing order; a payload
        /// for a tick older than the oldest retained tick throws
        /// <see cref="System.InvalidOperationException"/>.
        /// </summary>
        void Record(uint tick, in TPayload payload);

        /// <summary>All payloads recorded for a tick, in record order. Empty when none retained.</summary>
        IReadOnlyList<TPayload> Get(uint tick);

        /// <summary>Drop history older than <paramref name="oldestKeepTick"/>.</summary>
        void Prune(uint oldestKeepTick);

        void Clear();
    }
}
