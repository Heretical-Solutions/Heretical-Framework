using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Thin scheduling/orchestration driver (spec §4.3): diffs the desired
	/// set against residency, scores ops through the
	/// <see cref="ISchedulingPolicy"/>, executes as many as the hard budgets
	/// allow (ops/pass, in-flight, bytes/pass, ms/pass), cancels in-flight
	/// ops whose cell leaves the desired set, and drives the memory
	/// governor's eviction pass (grace timers + unload-radius hysteresis at
	/// steady state, LRU + distance + not-visible-first under ceiling
	/// pressure — spec §4.6).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Execution order is canonical: (score, then cell id ordinal) —
	/// determinism (decision R5). Hysteresis is everywhere: the desired set
	/// loads at <see cref="IStreamingAnchor.LoadRadius"/>, residents unload
	/// only beyond <see cref="IStreamingAnchor.UnloadRadius"/>, and eviction
	/// additionally waits out the grace window.
	/// </para>
	/// <para>
	/// Pinned, interior and no-evict cells are never auto-unloaded/evicted
	/// (decision Q5/§4.6 flag policy — the memory governor respects the
	/// same exemptions under pressure).
	/// </para>
	/// <para>
	/// When a <see cref="HlodController"/> is attached, Promote/Demote ops
	/// act as transition markers: the controller registers one coalescing
	/// marker per representation swap and enqueues the swap's concrete
	/// load/unload ops itself; when a marker pops, remaining queue work
	/// defers to the next pass (HLOD pass budget), spreading a transition's
	/// loads across passes. Without a controller the markers are inert —
	/// popping one costs nothing and defers nothing. Governor eviction
	/// never touches a cell mid-transition (transition protection).
	/// </para>
	/// </remarks>
	public sealed class StreamingScheduler
	{
		/// <summary>
		/// Pass clock seam: milliseconds elapsed within the current pass.
		/// Injectable for deterministic tests; defaults to a stopwatch.
		/// </summary>
		public interface IPassClock
		{
			/// <summary>Restarts the clock for a new pass.</summary>
			void Restart();

			/// <summary>Milliseconds elapsed since <see cref="Restart"/>.</summary>
			double ElapsedMilliseconds { get; }
		}

		private sealed class StopwatchPassClock : IPassClock
		{
			private readonly System.Diagnostics.Stopwatch stopwatch =
				new System.Diagnostics.Stopwatch();

			public void Restart() => stopwatch.Restart();

			public double ElapsedMilliseconds =>
				stopwatch.ElapsedTicks * (1000.0 / System.Diagnostics.Stopwatch.Frequency);
		}

		/// <summary>
		/// Mutable counters backing the <see cref="IStreamingStats"/>
		/// snapshot (shared with <see cref="StreamingStats"/>).
		/// </summary>
		public sealed class MutableCounters
		{
			internal long PassCount;
			internal int InFlightGauge;
			internal int QueueDepthGauge;
			internal int ResidentGauge;

			/// <summary>Load ops started.</summary>
			public long LoadsStarted;

			/// <summary>Load ops completed.</summary>
			public long LoadsCompleted;

		/// <summary>
		/// Unload ops started. Unloads are synchronous (spec §4.5 async
		/// machinery covers loads only), so every started unload completes
		/// within the same call — the two counters always agree.
		/// </summary>
		public long UnloadsStarted;

		/// <summary>
		/// Unload ops completed (see <see cref="UnloadsStarted"/> — always
		/// equal; kept separate so the spec §8 counter pair stays explicit).
		/// </summary>
		public long UnloadsCompleted;

			/// <summary>Promote ops started.</summary>
			public long PromotesStarted;

			/// <summary>Promote ops completed.</summary>
			public long PromotesCompleted;

			/// <summary>Demote ops started.</summary>
			public long DemotesStarted;

			/// <summary>Demote ops completed.</summary>
			public long DemotesCompleted;

			/// <summary>In-flight ops cancelled.</summary>
			public long Cancels;

			/// <summary>Loads that failed.</summary>
			public long Failures;

			/// <summary>Memory-governor trips observed (refused reservations).</summary>
			public long BudgetTrips;
		}

		private sealed class InFlightEntry
		{
			public StreamingOpKind Kind;

			public StreamingCell Cell;

			public IStreamingHandle Handle;
		}

		private readonly IStreamingManifest manifest;

		private readonly ICellContentLoader loader;

		private readonly IAssetInstanceAdapter adapter;

		private readonly MemoryGovernor governor;

		private readonly IMemoryEstimator estimator;

		private readonly ISchedulingPolicy schedulingPolicy;

		private readonly IEvictionPolicy evictionPolicy;

		private readonly StreamingBudgets budgets;

		private readonly StreamingEvents events;

		private readonly StreamingQueue queue;

		private readonly ResidentRegistry registry = new ResidentRegistry();

		private readonly List<InFlightEntry> inFlight = new List<InFlightEntry>();

		private readonly List<EvictionCandidate> evictionBuffer =
			new List<EvictionCandidate>();

		private readonly List<IStreamingAnchor> lastAnchors =
			new List<IStreamingAnchor>();

		private readonly IPassClock clock;

		private readonly MutableCounters counters = new MutableCounters();

		private long currentPass;

		private int residencyCount;

		private bool isProcessing;

		private readonly HlodController hlodController;

		private readonly List<Vector3> hlodPositions = new List<Vector3>();

		private bool hlodPassBudgetTripped;

		/// <summary>Consecutive-passes eviction grace (grace timer, spec §4.3 step 6).</summary>
		private readonly long evictionGracePasses;

		public StreamingScheduler(
			IStreamingManifest manifest,
			ICellContentLoader loader,
			IAssetInstanceAdapter adapter,
			IMemoryBudget memoryBudget = null,
			ISchedulingPolicy schedulingPolicy = null,
			IEvictionPolicy evictionPolicy = null,
			StreamingBudgets budgets = null,
			StreamingEvents events = null,
			IPassClock clock = null,
			long evictionGracePasses = 2,
			HlodController hlodController = null,
			IMemoryEstimator estimator = null,
			MemoryGovernor memoryGovernor = null)
		{
			this.manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
			this.loader = loader ?? throw new ArgumentNullException(nameof(loader));
			this.adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
			this.schedulingPolicy = schedulingPolicy ?? new DefaultSchedulingPolicy();
			this.evictionPolicy = evictionPolicy ?? new DefaultEvictionPolicy(evictionGracePasses);
			this.hlodController = hlodController;
			this.budgets = budgets ?? new StreamingBudgets();
			this.events = events ?? new StreamingEvents();
			this.clock = clock ?? new StopwatchPassClock();
			this.evictionGracePasses = evictionGracePasses < 0 ? 0 : evictionGracePasses;

			// Stage 6: the governor owns reservation accounting and the
			// eviction driver. Explicit governor wins; a legacy bare
			// IMemoryBudget is upgraded in place (its ceiling is kept).
			if (memoryGovernor != null)
			{
				governor = memoryGovernor;
			}
			else if (memoryBudget != null)
			{
				governor = new MemoryGovernor(
					memoryBudget.CeilingBytes > 0 ? memoryBudget.CeilingBytes : long.MaxValue,
					null,
					this.evictionPolicy);
			}

			this.estimator =
				estimator
				?? (governor != null ? governor.Estimator : new DefaultMemoryEstimator());

			if (governor != null)
				governor.CeilingTripped += OnCeilingTripped;

			queue = new StreamingQueue(this.schedulingPolicy);
		}

		/// <summary>The hard budgets.</summary>
		public StreamingBudgets Budgets => budgets;

		/// <summary>The event hub.</summary>
		public StreamingEvents Events => events;

		/// <summary>Pending queue depth.</summary>
		public int QueueDepth => queue.Count;

		/// <summary>
		/// Pending ops in canonical execution order (score, then id ordinal).
		/// Read-only diagnostic surface — the editor residency/queue views
		/// (spec §6 StreamingDebugger) and debuggers enumerate it to show
		/// WHAT is queued, not just how deep.
		/// </summary>
		public IReadOnlyList<StreamingOp> PendingOps => queue.Pending;

		/// <summary>Currently in-flight op count.</summary>
		public int InFlightCount => inFlight.Count;

		/// <summary>
		/// Appends the ids of every in-flight load (handles issued, not yet
		/// resolved), in tracking order. Diagnostic surface for the editor
		/// debugger — the in-flight LIST itself stays private.
		/// Not cleared; appended to.
		/// </summary>
		public void FillInFlightCells(List<StreamingCellId> destination)
		{
			if (destination == null)
				throw new ArgumentNullException(nameof(destination));

			for (int i = 0; i < inFlight.Count; i++)
				if (inFlight[i].Kind == StreamingOpKind.Load)
					destination.Add(inFlight[i].Cell.Id);
		}

		/// <summary>Currently resident (presented) cell count.</summary>
		public int ResidentCount => residencyCount;

		/// <summary>Monotonic pass index.</summary>
		public long CurrentPass => currentPass;

		/// <summary>The attached HLOD controller, or null (flat streaming).</summary>
		public HlodController Hlod => hlodController;

		/// <summary>The memory governor, or null (unbounded memory).</summary>
		public MemoryGovernor Governor => governor;

		/// <summary>The estimate/measure source for reservation accounting.</summary>
		public IMemoryEstimator Estimator => estimator;

		/// <summary>Live counters (mutated in place by each pass).</summary>
		public MutableCounters Counters => counters;

		/// <summary>Number of tracked cells (any state but Unloaded).</summary>
		public int TrackedCount => registry.Count;

		/// <summary>
		/// Tracked cells currently holding a load handle (diagnostic hook,
		/// spec §8: "held handles"). A held handle is either in flight
		/// (still loading) or retained as a completed residency token until
		/// the cell unloads.
		/// </summary>
		internal int HeldHandleCount
		{
			get
			{
				int count = 0;

				foreach (KeyValuePair<int, ResidentRegistry.Entry> pair in registry)
					if (pair.Value.Cell.Handle != null)
						count++;

				return count;
			}
		}

		/// <summary>Current state of one cell.</summary>
		public CellState GetState(StreamingCellId cell)
		{
			return registry.TryGet(cell, out ResidentRegistry.Entry entry)
				? entry.Cell.State
				: CellState.Unloaded;
		}

		/// <summary>
		/// One streaming pass over an already-computed desired set: cancel
		/// ops for undesired cells, diff, enqueue, execute under budgets,
		/// drive the governor eviction, poll in-flight handles.
		/// </summary>
		public void Process(DesiredSetResult desired)
		{
			if (desired == null)
				throw new ArgumentNullException(nameof(desired));

			if (isProcessing)
				throw new InvalidOperationException(
					"[StreamingScheduler] Re-entrant Process is not supported");

			isProcessing = true;

			try
			{
				clock.Restart();

				currentPass++;

				hlodPassBudgetTripped = false;

				governor?.BeginPass();

				// ---- Step 0: poll in-flight completions (previous passes).

				PollInFlight();

				// ---- Step 0.5: HLOD selection + transition starts (before
				// cancel/diff, so the new selection gates both).

				UpdateHlodSelection(desired);

				// ---- Step 1: cancel ops whose cell left the desired set.

				CancelUndesired(desired);

				// ---- Step 2: update continuity and diff desired vs. resident.

				UpdateTrackingAndEnqueue(desired);

				// ---- Step 3: execute the queue under hard budgets.

				ExecuteQueue();

				// ---- Step 4: governor eviction pass (grace timers and
				// unload-radius hysteresis at steady state; ceiling ×
				// headroom target under memory pressure, spec §4.6).

				EvictEligible();

				// ---- Step 5: poll again — synchronous loaders complete
				// within this pass.

				PollInFlight();

				// ---- Step 5.5: HLOD transition advancement — after the
				// final poll, so synchronous loaders let a transition
				// complete within its starting pass and the outgoing
				// representation unloads exactly one pass later (the
				// overlap window, spec §4.4).

				hlodController?.Advance(this, currentPass);

				// ---- Step 6: bookkeeping counters.

				counters.PassCount = currentPass;
				counters.InFlightGauge = inFlight.Count;
				counters.QueueDepthGauge = queue.Count;
				counters.ResidentGauge = residencyCount;
			}
			finally
			{
				isProcessing = false;
			}
		}

		/// <summary>
		/// Convenience pass: computes the desired set first, then processes.
		/// </summary>
		public void Process(
			IReadOnlyList<IStreamingAnchor> anchors,
			IWorldOffsetProvider offsetProvider,
			ISpatialIndex<StreamingCellId, SpacePartitioning.AABB3, Vector3> regionIndex,
			DesiredSetComputer computer,
			DesiredSetResult output)
		{
			computer.Compute(anchors, offsetProvider, manifest, regionIndex, output);

			lastAnchors.Clear();

			hlodPositions.Clear();

			if (anchors != null)
			{
				lastAnchors.AddRange(anchors);

				// View positions for the HLOD metric: manifest-space, same
				// translation DesiredSetComputer applies to anchor positions.
				Vector3 offset =
					offsetProvider != null
						? offsetProvider.CurrentOffset
						: Vector3.Zero;

				for (int i = 0; i < anchors.Count; i++)
					hlodPositions.Add(anchors[i].Position + offset);
			}

			Process(output);
		}

		private void PollInFlight()
		{
			for (int i = inFlight.Count - 1; i >= 0; i--)
			{
				InFlightEntry entry = inFlight[i];

				if (entry.Kind != StreamingOpKind.Load)
					continue;

				switch (entry.Handle.State)
				{
					case LoadState.Ready:
						inFlight.RemoveAt(i);
						FinalizeLoad(entry);
						break;

					case LoadState.Failed:
						inFlight.RemoveAt(i);
						FailLoad(entry);
						break;

					case LoadState.Cancelled:
						inFlight.RemoveAt(i);
						break;
				}
			}
		}

		private void CancelUndesired(DesiredSetResult desired)
		{
			// Pending queue ops for undesired cells are dropped (an unload
			// op for a cell that stays undesired is redundant — eviction
			// handles residents). Transition markers and cells taking part
			// in an HLOD transition are exempt.
			for (int i = queue.Pending.Count - 1; i >= 0; i--)
			{
				StreamingOp op = queue.Pending[i];

				if (desired.IsDesired(op.Cell.Id))
					continue;

				if (op.Kind != StreamingOpKind.Load)
					continue;

				if (IsTransitionProtected(op.Cell.Id))
					continue;

				queue.Remove(op.Cell.Id);
			}

			// In-flight loads for undesired cells are cancelled — handles
			// are refcounted and cancellation is idempotent/safe. Loads
			// belonging to an HLOD transition (e.g. demotion children, which
			// are transiently undesired while they load) are exempt.
			for (int i = inFlight.Count - 1; i >= 0; i--)
			{
				InFlightEntry entry = inFlight[i];

				if (entry.Kind != StreamingOpKind.Load)
					continue;

				// A load whose reservation was REFUSED this pass stays queued
				// (the governor's eviction pass is making room for it) — it
				// must never start, desired or not. Its tracked entry and
				// queue op stay; they belong to the retry, not to the load.
				if (queue.Contains(entry.Cell.Id))
					continue;

				if (desired.IsDesired(entry.Cell.Id))
					continue;

				if (IsTransitionProtected(entry.Cell.Id))
					continue;

				loader.Cancel(entry.Handle);

				loader.Release(entry.Handle);

				// The reservation made when the load started leaves with it
				// (reserve/release balance, spec §8).
				governor?.ReleaseAll(entry.Cell.Id);

				entry.Cell.TransitionTo(CellState.Unloaded);

				registry.Remove(entry.Cell.Id);

				inFlight.RemoveAt(i);

				counters.Cancels++;
			}
		}

		private void UpdateTrackingAndEnqueue(DesiredSetResult desired)
		{
			List<CellInterestInfo> candidates = desired.Candidates;

			for (int i = 0; i < candidates.Count; i++)
			{
				CellInterestInfo info = candidates[i];

				if (!info.Desired)
					continue;

				StreamingCellId id = info.Descriptor.Id;

				// HLOD: only the cell the selection resolved for this
				// representation may load; suppressed cells keep their
				// resolved parent (or wait out a proxy-first drain phase).
				if (!IsSelectedForLoading(id))
					continue;

				if (registry.TryGet(id, out ResidentRegistry.Entry entry))
				{
					entry.LastNeededPass = currentPass;

					entry.ConsecutiveDesiredPasses++;

					// Already queued/loading/resident — no new op.
					continue;
				}

				var cell = new StreamingCell(in info.Descriptor);

				entry = registry.Register(cell, currentPass);

				queue.Enqueue(new StreamingOpInfo(
					StreamingOpKind.Load,
					id,
					info.MinDistance,
					info.Visible,
					info.Descriptor.EstimatedBytes,
					entry.ConsecutiveDesiredPasses));

				events.RaiseCellQueued(id);
			}
		}

		private void ExecuteQueue()
		{
			int opsStarted = 0;

			long bytesStarted = 0;

			while (true)
			{
				if (opsStarted >= budgets.MaxOpsStartedPerPass)
					return;

				if (inFlight.Count >= budgets.MaxInFlight)
					return;

				if (clock.ElapsedMilliseconds >= budgets.MaxMainThreadMsPerPass)
				{
					events.RaiseBudgetTripped("MaxMainThreadMsPerPass");
					return;
				}

				StreamingOp op = queue.Pop();

				if (op == null)
					return;

				// HLOD promote/demote markers: the transition's loads defer
				// to the next pass (HLOD pass budget — spreads a swap's
				// loads instead of bursting them). Without a controller the
				// marker is inert.
				if (op.Kind == StreamingOpKind.Promote
					|| op.Kind == StreamingOpKind.Demote)
				{
					if (hlodController != null)
					{
						hlodPassBudgetTripped = true;

						events.RaiseBudgetTripped("HlodPassBudget");

						return;
					}

					continue;
				}

				if (!manifest.TryGet(op.Cell.Id, out StreamingCellDescriptor descriptor))
					continue;

				if (op.Kind == StreamingOpKind.Unload)
				{
					StartUnload(descriptor);

					opsStarted++;

					continue;
				}

				// Load.

				// Stale-op guard: the cell may have become resident/loading
				// since the op was enqueued (HLOD transitions touch shared
				// children). Never re-load, and never take a second
				// reservation for it.
				if (registry.TryGet(descriptor.Id, out ResidentRegistry.Entry existing)
					&& (existing.Cell.State == CellState.Resident
						|| existing.Cell.State == CellState.Loading))
				{
					continue;
				}

				long estimate = estimator.Estimate(in descriptor);

				if (bytesStarted + estimate > budgets.MaxNewBytesPerPass)
				{
					events.RaiseBudgetTripped("MaxNewBytesPerPass");

					// Re-enqueue for the next pass.
					queue.Enqueue(new StreamingOpInfo(
						StreamingOpKind.Load,
						descriptor.Id,
						op.DistanceToNearestAnchor,
						op.Visible,
						descriptor.EstimatedBytes,
						op.ConsecutiveDesiredPasses));

					return;
				}

				if (governor != null
					&& !governor.TryReserve(estimate, descriptor.Id))
				{
					events.RaiseBudgetTripped("MemoryCeiling");

					// The governor's eviction pass later in this same pass
					// sees the refused demand and evicts to make room.
					queue.Enqueue(new StreamingOpInfo(
						StreamingOpKind.Load,
						descriptor.Id,
						op.DistanceToNearestAnchor,
						op.Visible,
						descriptor.EstimatedBytes,
						op.ConsecutiveDesiredPasses));

					return;
				}

				bytesStarted += estimate;

				opsStarted++;

				counters.LoadsStarted++;

				StartLoad(descriptor, op);
			}
		}

		private void StartLoad(in StreamingCellDescriptor descriptor, StreamingOp op)
		{
			if (!registry.TryGet(descriptor.Id, out ResidentRegistry.Entry entry))
				return;

			// Stale-op guard: the cell may have become resident/loading since the
			// op was enqueued (HLOD transitions touch shared children). Never
			// re-load; Resident/Loading cells are already on their way.
			if (entry.Cell.State == CellState.Resident
				|| entry.Cell.State == CellState.Loading)
			{
				return;
			}

			IStreamingHandle handle = loader.BeginLoad(in descriptor, LoadPriority.Normal);

			entry.LastPriority = LoadPriority.Normal;

			if (entry.Cell.State == CellState.Unloaded)
				entry.Cell.TransitionTo(CellState.Queued, handle);

			entry.Cell.TransitionTo(CellState.Loading, handle);

			inFlight.Add(new InFlightEntry
			{
				Kind = StreamingOpKind.Load,
				Cell = entry.Cell,
				Handle = handle,
			});

			events.RaiseCellLoading(descriptor.Id);
		}

		private void StartUnload(in StreamingCellDescriptor descriptor)
		{
			if (!registry.TryGet(descriptor.Id, out ResidentRegistry.Entry entry))
				return;

			UnloadTracked(entry);
		}

		private void FinalizeLoad(InFlightEntry entry)
		{
			StreamingCell cell = entry.Cell;

			if (!entry.Handle.TryGetResult(out ILoadedContent content))
			{
				FailLoad(entry);
				return;
			}

			// Stage 6: measured-delta refinement — the loader-reported
			// measured cost replaces the manifest estimate in the
			// reservation; the drift lands in the stats gauge.
			if (governor != null)
			{
				StreamingCellDescriptor cellDescriptor = cell.Descriptor;

				governor.ReportMeasured(in cellDescriptor, content);
			}

			if (cell.State == CellState.Loading)
				cell.TransitionTo(CellState.Loaded);

			if (cell.State == CellState.Loaded)
				cell.TransitionTo(CellState.Activating);

			adapter.Present(cell, content);

			if (cell.State == CellState.Activating)
				cell.TransitionTo(CellState.Resident);

			residencyCount++;

			counters.LoadsCompleted++;

			events.RaiseCellResident(cell.Id);
		}

		private void FailLoad(InFlightEntry entry)
		{
			StreamingCell cell = entry.Cell;

			if (cell.State == CellState.Loading
				|| cell.State == CellState.Loaded
				|| cell.State == CellState.Activating)
			{
				cell.TransitionTo(CellState.Unloaded);
			}

			// A failed load releases its reservation with the handle.
			governor?.ReleaseAll(cell.Id);

			registry.Remove(cell.Id);

			counters.Failures++;

			events.RaiseLoadFailed(cell.Id, "Load failed");
		}

		private void EvictEligible()
		{
			evictionBuffer.Clear();

			// Candidate collection (spec §4.3 step 6 + §4.6): residents past
			// their grace timer; pinned/interior/no-evict cells are exempt
			// under ALL circumstances; cells mid-HLOD-transition are never
			// evicted out from under a swap. The within-unload-radius split
			// (steady-state tier vs. pressure tier) is the governor's
			// selection concern, not the collection's.
			foreach (KeyValuePair<int, ResidentRegistry.Entry> pair in registry)
			{
				ResidentRegistry.Entry entry = pair.Value;

				if (IsTransitionProtected(entry.Cell.Id))
					continue;

				// Grace timer: the cell survives exactly
				// 'evictionGracePasses' consecutive undesired passes and is
				// evicted on the next one.
				if (currentPass - entry.LastNeededPass <= evictionGracePasses)
					continue;

				StreamingCellFlags flags = entry.Cell.Descriptor.Flags;

				if ((flags & StreamingCellFlags.Pinned) != 0
					|| (flags & StreamingCellFlags.Interior) != 0
					|| (flags & StreamingCellFlags.NoEvict) != 0)
				{
					continue;
				}

				CellState state = entry.Cell.State;

				if (state != CellState.Resident && state != CellState.Loaded)
					continue;

				SpacePartitioning.AABB3 bounds = entry.Cell.Descriptor.Bounds;

				bool withinUnloadRadius = IsWithinAnyUnloadRadius(in bounds);

				var candidate = new EvictionCandidate(
					entry.Cell.Id,
					entry.LastNeededPass,
					entry.LastPriority,
					governor != null
						? governor.GetAccountedBytes(entry.Cell.Id)
						: entry.Cell.Descriptor.EstimatedBytes,
					NearestAnchorDistance(in bounds),
					IsWithinAnyAnchorVolume(in bounds),
					withinUnloadRadius);

				if (!evictionPolicy.CanEvict(in candidate, currentPass))
					continue;

				evictionBuffer.Add(candidate);
			}

			if (evictionBuffer.Count == 0)
				return;

			// The governor orders (through the eviction policy) and selects
			// the eviction prefix: the whole steady-state tier, plus enough
			// pressure candidates to get under ceiling × headroom / fit the
			// refused demand.
			int toEvict =
				governor != null
					? governor.SelectEvictions(evictionBuffer)
					: SelectLegacyEvictions(evictionBuffer);

			if (toEvict <= 0)
				return;

			events.RaiseEvictionStarted(
				governor != null ? governor.CeilingBytes : 0);

			for (int i = 0; i < toEvict; i++)
			{
				if (!registry.TryGet(evictionBuffer[i].Cell, out ResidentRegistry.Entry entry))
					continue;

				UnloadTracked(entry);
			}

			events.RaiseEvictionCompleted(toEvict);
		}

		/// <summary>
		/// Governor-less eviction (no memory budget attached): the classic
		/// steady-state tier only — grace-expired residents beyond every
		/// anchor's unload radius, LRU-first via the eviction policy.
		/// </summary>
		/// <remarks>
		/// In-band (hysteresis) candidates are SKIPPED, not used as a cut
		/// point: the policy orders LRU-first, so a band cell with an older
		/// last-needed pass sorts ahead of genuinely beyond-radius cells —
		/// breaking at it would shield the whole steady-state tier behind
		/// it forever (fuzz seed 23: a beyond-radius grace-expired cell
		/// stayed resident indefinitely while a band cell held the prefix).
		/// </remarks>
		private int SelectLegacyEvictions(List<EvictionCandidate> candidates)
		{
			evictionPolicy.OrderCandidates(candidates);

			int selected = 0;

			for (int i = 0; i < candidates.Count; i++)
			{
				if (candidates[i].WithinUnloadRadius)
					continue;

				selected++;
			}

			return selected;
		}

		/// <summary>
		/// True when the cell's bounds are within ANY remembered anchor's
		/// unload radius (or intersect its volume). Anchors are remembered
		/// from the last convenience pass; anchor-free passes fall back to
		/// grace-timer-only eviction.
		/// </summary>
		private bool IsWithinAnyUnloadRadius(in SpacePartitioning.AABB3 bounds)
		{
			for (int i = 0; i < lastAnchors.Count; i++)
			{
				IStreamingAnchor anchor = lastAnchors[i];

				if (anchor.Volume != null && anchor.Volume.Intersects(in bounds))
					return true;

				if (DistancePointToAabb(anchor.Position, in bounds) <= anchor.UnloadRadius)
					return true;
			}

			return false;
		}

		/// <summary>
		/// True when any remembered anchor's volume sees the cell (the
		/// not-visible-first eviction input).
		/// </summary>
		private bool IsWithinAnyAnchorVolume(in SpacePartitioning.AABB3 bounds)
		{
			for (int i = 0; i < lastAnchors.Count; i++)
			{
				IStreamingVolume volume = lastAnchors[i].Volume;

				if (volume != null && volume.Intersects(in bounds))
					return true;
			}

			return false;
		}

		/// <summary>
		/// Distance from the nearest remembered anchor to the cell's bounds
		/// (the distance eviction input); MaxValue without anchors.
		/// </summary>
		private float NearestAnchorDistance(in SpacePartitioning.AABB3 bounds)
		{
			float nearest = float.MaxValue;

			for (int i = 0; i < lastAnchors.Count; i++)
			{
				float distance = DistancePointToAabb(lastAnchors[i].Position, in bounds);

				if (distance < nearest)
					nearest = distance;
			}

			return nearest;
		}

		private static float DistancePointToAabb(
			System.Numerics.Vector3 point,
			in SpacePartitioning.AABB3 bounds)
		{
			System.Numerics.Vector3 closest =
				System.Numerics.Vector3.Clamp(point, bounds.Min, bounds.Max);

			return System.Numerics.Vector3.Distance(point, closest);
		}

		private void UnloadTracked(ResidentRegistry.Entry entry)
		{
			StreamingCell cell = entry.Cell;

			// Unloads are synchronous: started and completed in one call.
			counters.UnloadsStarted++;

			if (cell.State == CellState.Resident)
			{
				cell.TransitionTo(CellState.Evicting);

				adapter.Hide(cell);

				residencyCount--;
			}

			IStreamingHandle handle = cell.Handle;

			if (handle != null)
				loader.Release(handle);

			// Release whatever is currently booked for the cell (estimate
			// or refined measured value) — never the raw estimate, which
			// would leak the refined delta into the accounting.
			governor?.ReleaseAll(cell.Id);

			if (cell.State != CellState.Unloaded)
				cell.TransitionTo(CellState.Unloaded);

			registry.Remove(cell.Id);

			counters.UnloadsCompleted++;

			events.RaiseCellUnloaded(cell.Id);
		}

		// ================================================================
		// HLOD integration surface (controller-driven, spec §4.4)
		// ================================================================

		/// <summary>
		/// Lets the attached controller recompute the selection and start
		/// transitions. Without a controller this is a no-op.
		/// </summary>
		private void UpdateHlodSelection(DesiredSetResult desired)
		{
			hlodController?.Update(desired, hlodPositions, this, currentPass);
		}

		private bool IsSelectedForLoading(StreamingCellId id)
		{
			return hlodController == null
				|| hlodController.IsSelectedForLoading(id);
		}

		private bool IsTransitionProtected(StreamingCellId id)
		{
			return hlodController != null
				&& hlodController.IsTransitionProtected(id);
		}

		/// <summary>
		/// Enqueues (or coalesces) a load op for the cell, creating the
		/// tracked entry when the cell is new (transition children are
		/// transiently undesired and never enter the desired-set diff).
		/// Internal: transition driving is the controller's job.
		/// </summary>
		internal void EnqueueLoadOp(
			in StreamingCellDescriptor descriptor,
			float distance,
			bool visible)
		{
			if (!registry.TryGet(descriptor.Id, out ResidentRegistry.Entry entry))
			{
				var cell = new StreamingCell(in descriptor);

				entry = registry.Register(cell, currentPass);

				events.RaiseCellQueued(descriptor.Id);
			}
			else
			{
				// Already resident or loading: a load op is a no-op (HLOD
				// transitions may enqueue loads for children that are still
				// resident from the outgoing representation). Skip the
				// enqueue — a queued Load for a Resident cell would hit the
				// illegal Resident -> Loading transition at execution.
				if (entry.Cell.State == CellState.Resident
					|| entry.Cell.State == CellState.Loading
					|| entry.Cell.State == CellState.Queued)
				{
					entry.LastNeededPass = currentPass;
					return;
				}
			}

			queue.Enqueue(new StreamingOpInfo(
				StreamingOpKind.Load,
				descriptor.Id,
				distance,
				visible,
				descriptor.EstimatedBytes,
				entry.ConsecutiveDesiredPasses));
		}

		/// <summary>
		/// Enqueues (or coalesces) a promote/demote transition marker.
		/// </summary>
		internal void EnqueueTransitionMarker(StreamingOpKind kind, StreamingCellId pivot)
		{
			queue.Enqueue(new StreamingOpInfo(
				kind,
				pivot,
				float.MaxValue,
				false,
				0,
				0));
		}

		/// <summary>True when a promote/demote marker is queued.</summary>
		internal bool HasPendingTransitionMarker
		{
			get
			{
				IReadOnlyList<StreamingOp> pending = queue.Pending;

				for (int i = 0; i < pending.Count; i++)
					if (pending[i].Kind == StreamingOpKind.Promote
						|| pending[i].Kind == StreamingOpKind.Demote)
						return true;

				return false;
			}
		}

		/// <summary>
		/// True when a transition marker popped this pass and remaining
		/// queue work deferred to the next pass.
		/// </summary>
		internal bool HlodPassBudgetTripped => hlodPassBudgetTripped;

		/// <summary>
		/// Cancels pending/in-flight work and unloads the single tracked cell —
		/// one member of the outgoing representation of a completed HLOD swap.
		/// No pyramid lookup; safe no-op for untracked cells.
		/// </summary>
		internal void CancelAndUnloadCell(StreamingCellId id)
		{
			queue.Remove(id);

			if (!registry.TryGet(id, out ResidentRegistry.Entry entry))
				return;

			CancelInFlightFor(entry);

			UnloadTracked(entry);
		}

		/// <summary>
		/// Cancels pending/in-flight work and unloads every tracked cell of
		/// the pivot's subtree (inclusive) — the outgoing representation of
		/// a completed HLOD swap.
		/// </summary>
		internal void CancelAndUnloadCellOrSubtree(StreamingCellId pivot)
		{
			if (hlodController == null)
				return;

			// The pyramid APPENDS descendants (allocation-free contract) —
			// the scratch must be cleared per call or stale ids from earlier
			// subtree unloads are unloaded again here.
			hlodSubtreeScratch.Clear();

			hlodController.Pyramid.GetDescendants(pivot, hlodSubtreeScratch);

			hlodSubtreeScratch.Add(pivot);

			for (int i = 0; i < hlodSubtreeScratch.Count; i++)
			{
				StreamingCellId id = hlodSubtreeScratch[i];

				queue.Remove(id);

				if (!registry.TryGet(id, out ResidentRegistry.Entry entry))
					continue;

				CancelInFlightFor(entry);

				UnloadTracked(entry);
			}
		}

		private readonly List<StreamingCellId> hlodSubtreeScratch =
			new List<StreamingCellId>();

		/// <summary>
		/// Cancels and removes an in-flight load for the tracked cell, if
		/// any. Cancellation is always safe — handles are refcounted and
		/// idempotent (spec §4.3).
		/// </summary>
		private void CancelInFlightFor(ResidentRegistry.Entry entry)
		{
			for (int i = inFlight.Count - 1; i >= 0; i--)
			{
				InFlightEntry flight = inFlight[i];

				if (!ReferenceEquals(flight.Cell, entry.Cell))
					continue;

				loader.Cancel(flight.Handle);

				loader.Release(flight.Handle);

				inFlight.RemoveAt(i);
			}
		}

		/// <summary>
		/// Appends the ordinals of every tracked cell (any state but
		/// Unloaded). Not cleared; appended to. Internal — transition
		/// bookkeeping.
		/// </summary>
		internal void FillTrackedOrdinals(List<int> destination)
		{
			registry.FillTrackedOrdinals(destination);
		}

		/// <summary>
		/// Looks up the tracked state of a cell. Internal — transition
		/// bookkeeping.
		/// </summary>
		internal bool TryGetTrackedState(StreamingCellId id, out CellState state)
		{
			if (registry.TryGet(id, out ResidentRegistry.Entry entry))
			{
				state = entry.Cell.State;
				return true;
			}

			state = CellState.Unloaded;
			return false;
		}

		/// <summary>
		/// <see cref="HlodController"/>-driven HLOD enabled: with an
		/// attached controller the eviction/unload paths protect transition
		/// participants and the pyramid enforces one-representation
		/// semantics.
		/// </summary>
		internal bool HlodEnabled => hlodController != null;

		/// <summary>
		/// Appends the ids of every resident (presented) cell, in cell-id
		/// ordinal order (deterministic).
		/// </summary>
		public void GetResidents(List<StreamingCellId> destination)
		{
			registry.GetResidents(destination);
		}

		/// <summary>Total bytes currently reserved with the memory governor.</summary>
		public long TotalReservedBytes => governor != null ? governor.CurrentBytes : 0;

		/// <summary>
		/// Estimate-vs-measured drift gauge (spec §8), 0 without a governor.
		/// </summary>
		public long EstimateDriftBytes => governor != null ? governor.EstimateDriftBytes : 0;

		/// <summary>
		/// Fills <paramref name="levels"/> with the per-level resident-cell
		/// gauge (index = LOD level). Not cleared; indexes beyond the
		/// current pyramid depth stay untouched.
		/// </summary>
		public void FillResidentCellsPerLevel(List<int> levels)
		{
			registry.FillResidentCellsPerLevel(levels);
		}

		/// <summary>
		/// Governor trip → stats counter (spec §4.6: trips are counted).
		/// </summary>
		private void OnCeilingTripped(StreamingCellId cell)
		{
			counters.BudgetTrips++;
		}
	}
}
