using System;
using System.Threading;

using HereticalSolutions.Entities.Snapshots;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// Orchestrates rollback + resimulation over one
	/// <see cref="EntityUniverse"/>: restore the universe to the snapshot at
	/// tick S, then re-feed the recorded universe input stream for the
	/// half-open interval (S, N] — ticks S+1..N — through the supplied
	/// apply-input callback and fixed-timestep graph, fast-forwarding without
	/// view/IO stages. This composes the single-manager replay contract at
	/// universe level: the universe replays the SAME input stream across all
	/// domains at the declared boundary.
	///
	/// Replay contract (defined precisely):
	///
	/// - The snapshot at tick S represents the state at the END of tick S: the
	///   game applies tick S's inputs, steps the fixed graph over every
	///   domain, then calls <see cref="RecordTick"/> for tick S (which records
	///   the inputs and captures the end-of-tick universe state).
	/// - <see cref="Resimulate"/> restores universe snapshot S and, for each
	///   tick t in S+1..N, applies every input recorded for t in record order
	///   through the apply-input callback — a universe-wide application the
	///   caller routes across domains — and then steps the fixed-timestep
	///   graph once; the graph steps every domain. The inputs for tick S are
	///   NOT replayed — they are already reflected in snapshot S. The result
	///   is the state at the end of tick N, i.e. exactly what a snapshot at N
	///   would capture on the uninterrupted run.
	/// - An empty interval (S == N) is a restore only: no inputs are applied
	///   and the graph is not stepped.
	/// - Resimulation fails honestly when required history is unavailable:
	///   false when universe snapshot S was evicted, false when an input
	///   history tick in the replay interval was evicted, and false when the
	///   input history is empty over a non-empty interval (a replay that
	///   applies zero inputs would silently diverge from the control run).
	///   Ticks inside the window that were never recorded legitimately
	///   contribute no inputs. A target tick below the snapshot tick is a
	///   programmer error and throws.
	/// - Each recorded input is applied exactly once per replayed tick: the
	///   driver never re-applies an input outside the declared interval, so a
	///   one-shot effect carried by an input runs once per tick, exactly as on
	///   the uninterrupted run.
	/// - <see cref="RecordTick"/> must be called at the tick boundary after
	///   the tick's structural commands have been drained: the universe
	///   capture barrier rejects a capture over a non-quiescent universe.
	///
	/// Universe-level input recording: the universe owns one input history
	/// (<see cref="ITickHistory{TInput}"/>) for the whole universe, not one
	/// per domain — the replay contract is universe-level (one snapshot, one
	/// interval, one input stream), and the application's input routing
	/// decides which domain each payload mutates.
	///
	/// Determinism boundary: this driver captures and replays the universe's
	/// canonical state and every domain's entity component state and input
	/// payloads only. RNG state, event queues, system-internal state, network
	/// state (no network participation exists yet), view bindings, prototype
	/// links, stasis membership, and bridge projection mappings are outside
	/// the captured state; deterministic replay additionally requires the
	/// game-code contract — fixed timestep, deterministic math and physics,
	/// stable entity/iteration ordering, seeded RNG only.
	/// </summary>
	public sealed class UniverseResimulationDriver<TInput>
	{
		private readonly UniverseSnapshotStore _snapshots;
		private readonly ITickHistory<TInput> _inputHistory;
		private readonly Action<uint, TInput> _applyInput;
		private readonly Action<CancellationToken> _fixedTickGraph;

		public UniverseResimulationDriver(
			UniverseSnapshotStore snapshots,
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
		/// Roll back to the universe snapshot at <paramref name="fromTick"/>
		/// and resimulate forward to <paramref name="toTick"/> inclusive: the
		/// half-open input interval (fromTick, toTick] is replayed across all
		/// domains, one fixed graph step per tick. Returns false when the
		/// snapshot or the required input history is unavailable — including
		/// an empty input history over a non-empty interval, where the replay
		/// would apply zero inputs and silently diverge from the control run —
		/// and throws when <paramref name="toTick"/> precedes
		/// <paramref name="fromTick"/>.
		/// </summary>
		public bool Resimulate(uint fromTick, uint toTick, CancellationToken ct = default)
		{
			if (toTick < fromTick)
			{
				throw new ArgumentException(
					$"Resimulation target tick {toTick} precedes snapshot tick {fromTick}.",
					nameof(toTick));
			}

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
				return false; // snapshot evicted or rejected — caller should widen the ring or re-sync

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

				// Advance the fixed-step simulation one tick across all domains.
				_fixedTickGraph(ct);
			}

			return true;
		}

		/// <summary>
		/// Standard per-tick bookkeeping: records the given inputs for
		/// <paramref name="tick"/> in the universe input history (in order),
		/// then captures the universe snapshot at that tick. The driver never
		/// applies inputs itself — call this AFTER the tick's inputs have been
		/// applied, the fixed graph has stepped, and the tick's structural
		/// commands have been drained, so the captured snapshot represents the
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