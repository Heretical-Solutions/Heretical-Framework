using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Promotion/demotion controller over the HLOD tile pyramid (spec §4.4).
	/// Resolves, per pass, the level at which every relevant cell should be
	/// represented, and sequences the residency swap through the scheduler.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Selection rule: the metric produces a raw target level per relevant
	/// (desired or tracked) cell; hysteresis against the level the cell
	/// resolved at last pass suppresses boundary oscillation; the cell then
	/// resolves at the ancestor whose level bracket contains that target —
	/// a resolved parent suppresses its entire subtree.
	/// </para>
	/// <para>
	/// Transitions: a PROMOTION swaps a committed subtree for its parent
	/// proxy; a DEMOTION swaps the proxy for its children. Children-first
	/// mode (default, crossfade-friendly per decision Q3) keeps the outgoing
	/// representation resident until the incoming one is fully resident and
	/// unloads it one pass later — the one-pass overlap window. Proxy-first
	/// mode (memory-tight platforms) unloads the outgoing representation
	/// before the incoming one loads: never more than one representation at
	/// a time, at the price of a one-pass hole on demotions.
	/// </para>
	/// <para>
	/// Transition discipline: every transition registers a coalescing
	/// promote/demote marker op in the scheduler queue; when the marker
	/// pops, the HLOD pass budget trips and remaining load/unload ops defer
	/// to the next pass. This spreads a transition's loads across passes
	/// instead of bursting them.
	/// </para>
	/// <para>
	/// The controller is intentionally passive until the scheduler calls it:
	/// attach via <see cref="StreamingScheduler.Hlod"/>. Cells
	/// without pyramid structure (no parents) pass through untouched — a
	/// flat manifest streams exactly as before.
	/// </para>
	/// </remarks>
	public sealed class HlodController : IHlodController
	{
		/// <summary>One in-flight representation swap.</summary>
		private sealed class ActiveTransition
		{
			public StreamingCellId Pivot;

			public StreamingOpKind Kind;

			public long StartedPass;

			/// <summary>
			/// Proxy-first phase flag: true while the outgoing
			/// representation is draining; the incoming loads start once
			/// the outgoing set is fully untracked.
			/// </summary>
			public bool AwaitingUnload;

			/// <summary>
			/// Pass at which the incoming representation was first observed
			/// fully resident (-1 = not yet). The outgoing representation
			/// unloads on the NEXT pass — the one-pass overlap window.
			/// </summary>
			public long ReadyPass;

			/// <summary>Cells whose residency completes the transition.</summary>
			public readonly List<StreamingCellId> PendingLoads =
				new List<StreamingCellId>();

			/// <summary>Representations unloaded when the transition completes.</summary>
			public readonly List<StreamingCellId> Outgoing =
				new List<StreamingCellId>();
		}

		private readonly HlodPyramid pyramid;

		private readonly ILodMetric metric;

		private readonly HlodTransitionMode mode;

		private readonly float hysteresis;

		private readonly long timeoutPasses;

		/// <summary>
		/// Last pass's resolved level per relevant (tip) cell ordinal —
		/// the sticky state hysteresis is measured against.
		/// </summary>
		private readonly Dictionary<int, int> committedLevels =
			new Dictionary<int, int>();

		/// <summary>Currently committed resolved-representation ordinals.</summary>
		private readonly HashSet<int> committed = new HashSet<int>();

		private readonly List<ActiveTransition> active =
			new List<ActiveTransition>();

		// ---- Reusable scratch (allocation-free after warmup) ----

		private readonly List<Vector3> viewPositions = new List<Vector3>();

		private readonly List<int> relevant = new List<int>();

		private readonly HashSet<int> relevantSet = new HashSet<int>();

		private readonly HashSet<int> selected = new HashSet<int>();

		private readonly List<int> entryRep = new List<int>();

		private readonly List<int> entryTip = new List<int>();

		private readonly List<int> sortedScratch = new List<int>();

		private readonly List<int> ordinalScratch = new List<int>();

		private readonly List<StreamingCellId> idScratch =
			new List<StreamingCellId>();

		private readonly List<StreamingCellId> outgoingScratch =
			new List<StreamingCellId>();

		private readonly HashSet<int> dedupScratch = new HashSet<int>();

		private readonly Dictionary<int, CellInterestInfo> candidateInfo =
			new Dictionary<int, CellInterestInfo>();

		private float viewportHeightPixels = 1080f;

		private float tanHalfVerticalFov = 0.57735026f; // tan(30°) — 60° vertical fov

		public HlodController(
			HlodPyramid pyramid,
			ILodMetric metric,
			HlodTransitionMode mode = HlodTransitionMode.ChildrenFirst,
			float hysteresis = 0.1f,
			long transitionTimeoutPasses = 60)
		{
			this.pyramid = pyramid ?? throw new ArgumentNullException(nameof(pyramid));
			this.metric = metric ?? throw new ArgumentNullException(nameof(metric));
			this.mode = mode;
			this.hysteresis = hysteresis < 0f ? 0f : hysteresis;
			this.timeoutPasses =
				transitionTimeoutPasses < 1 ? 1 : transitionTimeoutPasses;
		}

		/// <summary>The pyramid this controller walks.</summary>
		public HlodPyramid Pyramid => pyramid;

		/// <summary>The LOD metric.</summary>
		public ILodMetric Metric => metric;

		/// <summary>Representation-swap discipline.</summary>
		public HlodTransitionMode Mode => mode;

		/// <summary>
		/// Band hysteresis factor applied by this controller in both
		/// directions: promotion requires crossing the coarser band boundary
		/// by (1+h), demotion requires crossing the finer one by (1−h).
		/// </summary>
		public float Hysteresis => hysteresis;

		/// <summary>
		/// Passes a transition may wait for its loads before it is dropped
		/// (self-healing: the selection is re-derived from scratch).
		/// </summary>
		public long TransitionTimeoutPasses => timeoutPasses;

		/// <summary>Viewport height in pixels (screen-error metric).</summary>
		public float ViewportHeightPixels
		{
			get => viewportHeightPixels;
			set => viewportHeightPixels = value;
		}

		/// <summary>tan(vertical fov / 2) of the view (screen-error metric).</summary>
		public float TanHalfVerticalFov
		{
			get => tanHalfVerticalFov;
			set => tanHalfVerticalFov = value;
		}

		/// <summary>Number of in-flight representation swaps (diagnostics).</summary>
		public int ActiveTransitionCount => active.Count;

		/// <inheritdoc/>
		public void ComputeTargetLevels(
			IReadOnlyList<StreamingCellId> candidates,
			Vector3 viewPosition,
			List<KeyValuePair<StreamingCellId, int>> targetLevels)
		{
			if (candidates == null || targetLevels == null)
				return;

			entryRep.Clear();
			entryTip.Clear();

			for (int i = 0; i < candidates.Count; i++)
			{
				StreamingCellId id = candidates[i];

				if (!pyramid.Contains(id))
				{
					// Flat cell: passes through at level 0.
					entryRep.Add(id.Ordinal);
					entryTip.Add(id.Ordinal);

					continue;
				}

				float distance = DistanceToCell(id, viewPosition);

				int raw = RawLevel(id, distance);

				StreamingCellId resolved = ResolveToLevel(id, raw);

				if (resolved.IsNull)
					continue; // covered by finer relatives

				entryRep.Add(resolved.Ordinal);
				entryTip.Add(id.Ordinal);
			}

			ResolveConflicts(entryRep, entryTip);

			dedupScratch.Clear();

			for (int i = 0; i < entryRep.Count; i++)
			{
				if (!dedupScratch.Add(entryRep[i]))
					continue;

				var id = new StreamingCellId(entryRep[i]);

				targetLevels.Add(
					new KeyValuePair<StreamingCellId, int>(id, pyramid.GetLevel(id)));
			}
		}

		// ================================================================
		// Scheduler-driven pass hooks (same-assembly integration surface).
		// ================================================================

		/// <summary>
		/// Recomputes the selection (which representation resolves each
		/// relevant cell) and starts the transitions the diff implies.
		/// Called by the scheduler after in-flight polling, before the
		/// cancel/diff steps.
		/// </summary>
		internal void Update(
			DesiredSetResult desired,
			IReadOnlyList<Vector3> positions,
			StreamingScheduler scheduler,
			long currentPass)
		{
			if (positions == null || positions.Count == 0)
				return;

			viewPositions.Clear();

			for (int i = 0; i < positions.Count; i++)
				viewPositions.Add(positions[i]);

			// Candidate interest lookup (distance/visibility for op scoring).
			candidateInfo.Clear();

			List<CellInterestInfo> candidates = desired.Candidates;

			for (int i = 0; i < candidates.Count; i++)
			{
				CellInterestInfo info = candidates[i];

				if (info.Desired)
					candidateInfo[info.Descriptor.Id.Ordinal] = info;
			}

			// ---- Relevant set: desired ∪ tracked ∪ transition-pending ----

			relevant.Clear();

			relevantSet.Clear();

			for (int i = 0; i < candidates.Count; i++)
			{
				CellInterestInfo info = candidates[i];

				if (!info.Desired)
					continue;

				int ordinal = info.Descriptor.Id.Ordinal;

				if (relevantSet.Add(ordinal))
					relevant.Add(ordinal);
			}

			ordinalScratch.Clear();

			scheduler.FillTrackedOrdinals(ordinalScratch);

			for (int i = 0; i < ordinalScratch.Count; i++)
				if (relevantSet.Add(ordinalScratch[i]))
					relevant.Add(ordinalScratch[i]);

			for (int t = 0; t < active.Count; t++)
			{
				List<StreamingCellId> pending = active[t].PendingLoads;

				for (int i = 0; i < pending.Count; i++)
					if (relevantSet.Add(pending[i].Ordinal))
						relevant.Add(pending[i].Ordinal);
			}

			relevant.Sort();

			// ---- Tip target levels (raw metric + band hysteresis) ----

			for (int i = 0; i < relevant.Count; i++)
			{
				var id = new StreamingCellId(relevant[i]);

				if (!pyramid.Contains(id))
					continue;

				float distance = MinDistance(id);

				int raw = RawLevel(id, distance);

				committedLevels[relevant[i]] = ApplyHysteresis(id, raw, distance);
			}

			// ---- Selection: walk the committed frontier ----
			// The selection moves the COMMITTED representation one level at
			// a time: a committed node demotes (to its children) when a
			// relevant tip in its subtree wants strictly finer; complete
			// sibling groups promote when every tip accepts the parent.
			// This keeps the selection coherent with in-flight transitions
			// (a multi-level jump never races a pending one-level swap).

			selected.Clear();

			foreach (int committedOrdinal in committed)
			{
				var committedId = new StreamingCellId(committedOrdinal);

				if (!pyramid.Contains(committedId))
				{
					// Flat cell or stale entry: passes through.
					selected.Add(committedOrdinal);

					continue;
				}

				// Drop entries that are neither tracked nor relevant — they
				// left the world (evicted after a teleport); nothing to
				// transition, nothing to select.
				if (!relevantSet.Contains(committedOrdinal)
					&& !scheduler.TryGetTrackedState(committedId, out _))
				{
					continue;
				}

				int committedLevel = pyramid.GetLevel(committedId);

				if (pyramid.GetChildCount(committedId) > 0
					&& AnyTipWantsFiner(committedId, committedLevel))
				{
					idScratch.Clear();

					pyramid.GetChildren(committedId, idScratch);

					for (int c = 0; c < idScratch.Count; c++)
						selected.Add(idScratch[c].Ordinal);
				}
				else
				{
					selected.Add(committedOrdinal);
				}
			}

			ApplyPromotions(selected);

			// Fresh tips: relevant cells outside every committed subtree.
			for (int i = 0; i < relevant.Count; i++)
			{
				var id = new StreamingCellId(relevant[i]);

				if (!pyramid.Contains(id))
				{
					selected.Add(relevant[i]);

					continue;
				}

				if (CoveredByCommitted(id))
					continue;

				if (!committedLevels.TryGetValue(relevant[i], out int level))
					continue;

				StreamingCellId resolved = ResolveToLevel(id, level);

				if (!resolved.IsNull)
					selected.Add(resolved.Ordinal);
			}

			// Finest-first conflict resolution between fresh reps and the
			// committed frontier.
			entryRep.Clear();
			entryTip.Clear();

			foreach (int ordinal in selected)
			{
				entryRep.Add(ordinal);
				entryTip.Add(ordinal);
			}

			ResolveConflicts(entryRep, entryTip);

			selected.Clear();

			for (int i = 0; i < entryRep.Count; i++)
				selected.Add(entryRep[i]);

			// ---- Transitions from the committed/selected diff ----

			bool budgetBlocked =
				scheduler.HlodPassBudgetTripped
				|| scheduler.HasPendingTransitionMarker;

			if (!budgetBlocked)
			{
				// Demotions first: committed proxies with finer selections
				// underneath (refinement is the quality-critical direction).
				sortedScratch.Clear();

				foreach (int ordinal in committed)
					sortedScratch.Add(ordinal);

				sortedScratch.Sort();

				for (int i = 0; i < sortedScratch.Count; i++)
				{
					int ordinal = sortedScratch[i];

					if (HasActivePivotFor(ordinal))
						continue;

					if (AnySelectedStrictDescendant(ordinal))
					{
						TryStartDemotion(
							new StreamingCellId(ordinal),
							scheduler,
							currentPass);
					}
				}

				// Promotions: selected nodes with committed reps underneath.
				sortedScratch.Clear();

				foreach (int ordinal in selected)
					sortedScratch.Add(ordinal);

				sortedScratch.Sort();

				for (int i = 0; i < sortedScratch.Count; i++)
				{
					int ordinal = sortedScratch[i];

					if (committed.Contains(ordinal))
						continue;

					if (!AnyCommittedStrictDescendant(ordinal))
						continue;

					if (HasRelatedActiveTransition(ordinal))
					{
						// A related transition is still in flight: the
						// promotion cannot register its swap this pass.
						// Defer the pivot out of the selection — otherwise
						// it would load through the normal desired-set path
						// with no transition owning the outgoing
						// representation's unload (co-residency leak).
						selected.Remove(ordinal);

						continue;
					}

					TryStartPromotion(
						new StreamingCellId(ordinal),
						scheduler,
						currentPass);
				}
			}

			// ---- Reconcile the committed frontier with the selection ----
			// A pending demotion keeps its proxy committed (the children are
			// transient until the swap completes); everything else commits
			// exactly what the selection resolved.

			committed.Clear();

			foreach (int ordinal in selected)
				committed.Add(ordinal);

			for (int t = 0; t < active.Count; t++)
			{
				ActiveTransition pivot = active[t];

				if (pivot.Kind == StreamingOpKind.Demote)
					RemoveStrictDescendantsOf(pivot.Pivot.Ordinal, committed);

				committed.Add(pivot.Pivot.Ordinal);
			}
		}

		/// <summary>
		/// Advances in-flight transitions: proxy-first drain phases, swap
		/// completion (outgoing unload + counters/events), timeout drops.
		/// Called by the scheduler at the end of the pass, after the final
		/// in-flight poll, so synchronous loads complete within the pass.
		/// </summary>
		internal void Advance(StreamingScheduler scheduler, long currentPass)
		{
			for (int i = active.Count - 1; i >= 0; i--)
			{
				ActiveTransition pivot = active[i];

				// Self-healing: a transition whose loads never complete
				// (external cancellation, budget starvation) is dropped;
				// the next Update re-derives the transition from scratch.
				if (currentPass - pivot.StartedPass > timeoutPasses)
				{
					active.RemoveAt(i);

					continue;
				}

				if (pivot.AwaitingUnload)
				{
					if (!AllUntracked(pivot.Outgoing, scheduler))
						continue;

					pivot.AwaitingUnload = false;

					// Proxy-first demotion starts its child loads only now
					// (promotions load through the normal desired-set path —
					// the hold lifts with the flag).
					if (pivot.Kind == StreamingOpKind.Demote)
					{
						for (int c = 0; c < pivot.PendingLoads.Count; c++)
							EnqueueChildLoad(scheduler, pivot.PendingLoads[c]);
					}
				}

				if (pivot.AwaitingUnload)
					continue;

				// A promotion whose outgoing reps are already gone (evicted,
				// cancelled) is materially complete — just commit the proxy.
				if (pivot.Kind == StreamingOpKind.Promote
					&& !AnyTracked(pivot.Outgoing, scheduler))
				{
					scheduler.Counters.PromotesCompleted++;

					scheduler.Events.RaiseCellPromoted(pivot.Pivot);

					MigrateCommittedFrontier(pivot);

					active.RemoveAt(i);

					continue;
				}

				if (!AllResident(pivot.PendingLoads, scheduler))
				{
					pivot.ReadyPass = -1;

					continue;
				}

				// Overlap window: the incoming representation is resident
				// for a full pass BEFORE the outgoing one unloads (spec
				// §4.4: children first, proxy unload one pass later).
				if (pivot.ReadyPass < 0)
				{
					pivot.ReadyPass = currentPass;

					continue;
				}

				if (currentPass <= pivot.ReadyPass)
					continue;

				// Swap: unload the outgoing representation, complete the op.
				for (int c = 0; c < pivot.Outgoing.Count; c++)
					scheduler.CancelAndUnloadCell(pivot.Outgoing[c]);

				// Migrate the committed frontier to the incoming
				// representation BEFORE retiring the transition: while a
				// demotion is pending the proxy stays committed (reconcile
				// rule), so without the migration the frontier keeps the
				// STALE pivot after its unload — a flip back to coarse then
				// finds the pivot "already committed", never registers the
				// promotion, and reloads the proxy through the normal
				// desired-set path with no swap owning the co-residency
				// (fuzz seed 777: demotion of the root retired, the anchor
				// walked out the next pass, and the root reloaded alongside
				// its resident grands — unprotected co-residency).
				MigrateCommittedFrontier(pivot);

				if (pivot.Kind == StreamingOpKind.Promote)
				{
					scheduler.Counters.PromotesCompleted++;

					scheduler.Events.RaiseCellPromoted(pivot.Pivot);
				}
				else
				{
					scheduler.Counters.DemotesCompleted++;

					scheduler.Events.RaiseCellDemoted(pivot.Pivot);
				}

				active.RemoveAt(i);
			}
		}

		/// <summary>
		/// Commits the retired transition's incoming representation to the
		/// frontier: outgoing ordinals out, pending-load (incoming) ordinals
		/// in. Called when a swap completes (or materially completes), so
		/// the next Update derives the selection from the representation
		/// that is ACTUALLY resident — keeping the tracked set and the
		/// committed frontier coherent (transition detection compares
		/// against committed; a stale entry suppresses the reverse
		/// transition and leaks unprotected co-residency).
		/// </summary>
		private void MigrateCommittedFrontier(ActiveTransition pivot)
		{
			for (int i = 0; i < pivot.Outgoing.Count; i++)
				committed.Remove(pivot.Outgoing[i].Ordinal);

			for (int i = 0; i < pivot.PendingLoads.Count; i++)
				committed.Add(pivot.PendingLoads[i].Ordinal);
		}

		/// <summary>
		/// True when the cell may load through the normal desired-set path
		/// this pass: the cell IS its selection (not suppressed by a resolved
		/// ancestor) and no proxy-first drain phase holds its load.
		/// </summary>
		internal bool IsSelectedForLoading(StreamingCellId id)
		{
			if (!selected.Contains(id.Ordinal))
				return false;

			for (int t = 0; t < active.Count; t++)
			{
				ActiveTransition pivot = active[t];

				if (!pivot.AwaitingUnload)
					continue;

				for (int i = 0; i < pivot.PendingLoads.Count; i++)
					if (pivot.PendingLoads[i].Ordinal == id.Ordinal)
						return false;
			}

			return true;
		}

		/// <summary>
		/// True when the cell takes part in an in-flight transition (as an
		/// incoming or outgoing representation) and must not be cancelled
		/// or evicted mid-swap. While protected, co-residency with the
		/// opposite side of the same swap is the sanctioned one-pass
		/// overlap window (spec §4.4).
		/// </summary>
		public bool IsTransitionProtected(StreamingCellId id)
		{
			for (int t = 0; t < active.Count; t++)
			{
				ActiveTransition pivot = active[t];

				if (pivot.Pivot.Ordinal == id.Ordinal)
					return true;

				for (int i = 0; i < pivot.PendingLoads.Count; i++)
					if (pivot.PendingLoads[i].Ordinal == id.Ordinal)
						return true;

				for (int i = 0; i < pivot.Outgoing.Count; i++)
					if (pivot.Outgoing[i].Ordinal == id.Ordinal)
						return true;
			}

			return false;
		}

		// ================================================================
		// Selection internals
		// ================================================================

		/// <summary>
		/// Raw metric level for a cell, clamped to the pyramid's depth.
		/// </summary>
		private int RawLevel(StreamingCellId id, float distance)
		{
			if (!pyramid.Manifest.TryGet(id, out StreamingCellDescriptor descriptor))
				return 0;

			int level = metric.ComputeTargetLevel(
				in descriptor,
				Vector3.Zero,
				distance,
				viewportHeightPixels,
				tanHalfVerticalFov);

			if (level < 0)
				return 0;

			int max = pyramid.Depth - 1;

			return level > max ? max : level;
		}

		/// <summary>
		/// Band hysteresis against the level the cell resolved at last pass:
		/// promotion requires the distance to exceed the coarser band
		/// boundary by (1+h); demotion requires it to drop below the finer
		/// one by (1−h). Between the two the previous level sticks.
		/// </summary>
		private int ApplyHysteresis(StreamingCellId id, int raw, float distance)
		{
			if (!committedLevels.TryGetValue(id.Ordinal, out int committedLevel))
				return raw;

			if (raw == committedLevel)
				return raw;

			if (raw > committedLevel)
			{
				// Coarsening: cross the boundary between committedLevel and
				// committedLevel+1, inflated by the hysteresis factor.
				float boundary = CoarsenBoundary(id, committedLevel + 1);

				return distance >= boundary * (1f + hysteresis)
					? raw
					: committedLevel;
			}

			// Refining: cross the boundary between committedLevel-1 and
			// committedLevel, deflated by the hysteresis factor.
			float refineBoundary = CoarsenBoundary(id, committedLevel);

			return distance <= refineBoundary * (1f - hysteresis)
				? raw
				: committedLevel;
		}

		/// <summary>
		/// The distance boundary between level-1 and level for the cell:
		/// the largest distance at which the cell still resolves at level
		/// or finer. Distance-band metrics expose their thresholds directly;
		/// other metrics are boundary-searched (a level-vs-distance response
		/// is monotone non-decreasing by contract).
		/// </summary>
		private float CoarsenBoundary(StreamingCellId id, int level)
		{
			if (level <= 0)
				return 0f;

			if (metric is DistanceBandsLodMetric bands)
			{
				IReadOnlyList<float> thresholds = bands.Thresholds;

				if (level > thresholds.Count)
					return float.PositiveInfinity;

				return thresholds[level - 1];
			}

			return FindBoundaryGeneric(id, level);
		}

		/// <summary>
		/// Binary search for the largest distance whose raw level is still
		/// &gt;= <paramref name="level"/> (i.e. the boundary into level-1).
		/// </summary>
		private float FindBoundaryGeneric(StreamingCellId id, int level)
		{
			const float Epsilon = 1e-3f;

			if (RawLevel(id, Epsilon) < level)
				return 0f;

			float lo = Epsilon;

			float hi = 1f;

			int guard = 0;

			while (RawLevel(id, hi) >= level && guard++ < 60)
			{
				lo = hi;

				hi *= 2f;

				if (hi > 1e8f)
					return 1e8f;
			}

			for (int iteration = 0; iteration < 48; iteration++)
			{
				float mid = (lo + hi) * 0.5f;

				if (RawLevel(id, mid) >= level)
					lo = mid;
				else
					hi = mid;
			}

			return lo;
		}

		/// <summary>
		/// True when any relevant tip in the cell's strict subtree wants a
		/// level finer than the cell's own (drives one-level demotion).
		/// </summary>
		private bool AnyTipWantsFiner(StreamingCellId id, int cellLevel)
		{
			for (int i = 0; i < relevant.Count; i++)
			{
				if (!committedLevels.TryGetValue(relevant[i], out int tipLevel))
					continue;

				if (tipLevel >= cellLevel)
					continue;

				if (pyramid.IsAncestorOf(id, new StreamingCellId(relevant[i])))
					return true;
			}

			return false;
		}

		/// <summary>
		/// True when no relevant tip in the node's strict subtree wants a
		/// level finer than the node's own (gate for promotion grouping).
		/// </summary>
		private bool AllTipsAccept(StreamingCellId id, int nodeLevel)
		{
			return !AnyTipWantsFiner(id, nodeLevel);
		}

		/// <summary>
		/// Collapses complete sibling groups in the selection into their
		/// parent when every relevant tip underneath accepts the parent's
		/// level; repeats upward until stable (a promotion can cascade
		/// through several levels in one pass — the swap is a single
		/// representation change and stays hole-free).
		/// </summary>
		private void ApplyPromotions(HashSet<int> selection)
		{
			int guard = 0;

			while (guard++ < 32)
			{
				// Snapshot (sorted — deterministic grouping order); the set
				// itself is mutated below.
				sortedScratch.Clear();

				foreach (int ordinal in selection)
					sortedScratch.Add(ordinal);

				sortedScratch.Sort();

				dedupScratch.Clear();

				bool changed = false;

				for (int s = 0; s < sortedScratch.Count; s++)
				{
					StreamingCellId parent =
						pyramid.GetParent(new StreamingCellId(sortedScratch[s]));

					if (parent.IsNull)
						continue;

					if (!dedupScratch.Add(parent.Ordinal))
						continue;

					// All children of the parent must be selected (the
					// whole subtree committed at the child level).
					idScratch.Clear();

					pyramid.GetChildren(parent, idScratch);

					bool complete = idScratch.Count > 0;

					for (int c = 0; c < idScratch.Count; c++)
					{
						if (!selection.Contains(idScratch[c].Ordinal))
						{
							complete = false;
							break;
						}
					}

					if (!complete)
						continue;

					if (!AllTipsAccept(parent, pyramid.GetLevel(parent)))
						continue;

					for (int c = 0; c < idScratch.Count; c++)
						selection.Remove(idScratch[c].Ordinal);

					selection.Add(parent.Ordinal);

					changed = true;
				}

				if (!changed)
					return;
			}
		}

		/// <summary>
		/// True when the cell is covered by the committed frontier: it IS a
		/// committed node or a (strict) descendant of one.
		/// </summary>
		private bool CoveredByCommitted(StreamingCellId id)
		{
			foreach (int committedOrdinal in committed)
			{
				if (committedOrdinal == id.Ordinal)
					return true;

				if (pyramid.IsAncestorOf(new StreamingCellId(committedOrdinal), id))
					return true;
			}

			return false;
		}

		/// <summary>
		/// Climbs from the cell to the ancestor whose level bracket contains
		/// <paramref name="level"/> (the resolved representation). Returns
		/// <see cref="StreamingCellId.Null"/> when the cell itself is coarser
		/// than the target — it cannot represent content finer than its own
		/// level; its coverage comes from its (relevant) descendants.
		/// </summary>
		private StreamingCellId ResolveToLevel(StreamingCellId id, int level)
		{
			if (pyramid.GetLevel(id) > level)
				return StreamingCellId.Null;

			StreamingCellId current = id;

			while (true)
			{
				StreamingCellId parent = pyramid.GetParent(current);

				if (parent.IsNull)
					return current;

				if (pyramid.GetLevel(parent) > level)
					return current;

				current = parent;
			}
		}

		/// <summary>
		/// <see cref="ResolveToLevel"/> with a ceiling: climbs no higher than
		/// <paramref name="maxLevel"/> (conflict resolution re-resolves the
		/// coarser side strictly below its conflicting ancestor).
		/// </summary>
		private StreamingCellId ResolveCapped(StreamingCellId id, int maxLevel)
		{
			StreamingCellId current = id;

			while (pyramid.GetLevel(current) < maxLevel)
			{
				StreamingCellId parent = pyramid.GetParent(current);

				if (parent.IsNull)
					break;

				if (pyramid.GetLevel(parent) > maxLevel)
					break;

				current = parent;
			}

			return current;
		}

		/// <summary>
		/// Enforces the selection antichain: a resolved parent suppresses its
		/// subtree, but a relevant descendant that wants MORE detail wins —
		/// the coarser entry is re-resolved one level down (finest-first
		/// conflict resolution). The capped re-resolution always lands at or
		/// below the source tip's target level, so the finer requirement
		/// dominates.
		/// </summary>
		private void ResolveConflicts(List<int> reps, List<int> tips)
		{
			int guard = 0;

			while (guard++ < 256)
			{
				int conflict = -1;

				for (int i = 0; i < reps.Count && conflict < 0; i++)
				{
					var a = new StreamingCellId(reps[i]);

					for (int j = 0; j < reps.Count; j++)
					{
						if (i == j)
							continue;

						if (pyramid.IsAncestorOf(a, new StreamingCellId(reps[j])))
						{
							conflict = i;
							break;
						}
					}
				}

				if (conflict < 0)
					return;

				// Re-resolve the coarser entry strictly below the conflict.
				var tip = new StreamingCellId(tips[conflict]);

				int maxLevel = pyramid.GetLevel(new StreamingCellId(reps[conflict])) - 1;

				StreamingCellId capped = ResolveCapped(tip, maxLevel);

				if (capped.Ordinal == reps[conflict])
				{
					// The coarse rep's own tip IS the coarse cell (a
					// committed-frontier entry): it cannot move down by
					// climbing. Replace it with its children — exactly one
					// level down — and let later iterations settle any new
					// conflicts. Without this the re-resolution is a no-op
					// and the ancestor/descendant pair survives in the
					// selection, breaking the antichain.
					reps.RemoveAt(conflict);
					tips.RemoveAt(conflict);

					idScratch.Clear();

					pyramid.GetChildren(capped, idScratch);

					for (int c = 0; c < idScratch.Count; c++)
					{
						reps.Add(idScratch[c].Ordinal);
						tips.Add(idScratch[c].Ordinal);
					}

					continue;
				}

				reps[conflict] = capped.Ordinal;
			}
		}

		private float MinDistance(StreamingCellId id)
		{
			if (!pyramid.TryGetBounds(id, out SpacePartitioning.AABB3 bounds))
				return 0f;

			float min = float.MaxValue;

			for (int i = 0; i < viewPositions.Count; i++)
			{
				float distance = DistancePointToAabb(viewPositions[i], in bounds);

				if (distance < min)
					min = distance;
			}

			return min == float.MaxValue ? 0f : min;
		}

		private float DistanceToCell(StreamingCellId id, Vector3 position)
		{
			if (!pyramid.TryGetBounds(id, out SpacePartitioning.AABB3 bounds))
				return 0f;

			return DistancePointToAabb(position, in bounds);
		}

		private static float DistancePointToAabb(Vector3 point, in SpacePartitioning.AABB3 bounds)
		{
			Vector3 closest = Vector3.Clamp(point, bounds.Min, bounds.Max);

			return Vector3.Distance(point, closest);
		}

		// ================================================================
		// Transition starts
		// ================================================================

		private bool TryStartDemotion(
			StreamingCellId pivotId,
			StreamingScheduler scheduler,
			long currentPass)
		{
			// Reversal: a demotion cancels an in-flight promotion of the
			// same pivot (the metric changed its mind mid-swap). The
			// promotion retires UNOBSERVED — its started-counter entry is
			// backed out (PromotesStarted/Completed must stay pairwise —
			// tests assert the pairing), and the cancellation is recorded
			// in Cancels like every other aborted op (spec §8).
			for (int i = active.Count - 1; i >= 0; i--)
			{
				ActiveTransition other = active[i];

				if (other.Kind == StreamingOpKind.Promote
					&& other.Pivot.Ordinal == pivotId.Ordinal)
				{
					active.RemoveAt(i);

					scheduler.Counters.PromotesStarted--;

					scheduler.Counters.Cancels++;
				}
			}

			// Related transitions never overlap: scopes are pivot subtrees.
			for (int i = 0; i < active.Count; i++)
				if (Related(active[i].Pivot, pivotId))
					return false;

			idScratch.Clear();

			pyramid.GetChildren(pivotId, idScratch);

			if (idScratch.Count == 0)
				return false;

			// The outgoing representation of a demotion is the proxy itself
			// (the committed frontier sits AT the pivot — children are the
			// incoming side and must never be unloaded by the swap).
			outgoingScratch.Clear();

			if (scheduler.TryGetTrackedState(pivotId, out _))
				outgoingScratch.Add(pivotId);

			if (mode == HlodTransitionMode.ProxyFirst)
			{
				if (outgoingScratch.Count == 0)
				{
					// Nothing tracked underneath — the swap is already
					// materially done (e.g. the proxy was never loaded, or
					// a cascade already replaced it). Committing a phantom
					// drain here would pin the committed frontier at the
					// stale pivot and corrupt follow-up transitions.
					scheduler.Counters.DemotesStarted++;
					scheduler.Counters.DemotesCompleted++;

					scheduler.Events.RaiseCellDemoted(pivotId);

					return true;
				}

				// Memory-tight path: the outgoing representation leaves
				// BEFORE the incoming one loads — never two representations.
				for (int i = 0; i < outgoingScratch.Count; i++)
					scheduler.CancelAndUnloadCellOrSubtree(outgoingScratch[i]);

				scheduler.EnqueueTransitionMarker(StreamingOpKind.Demote, pivotId);

				RegisterTransition(
					pivotId,
					StreamingOpKind.Demote,
					true,
					idScratch,
					outgoingScratch,
					currentPass);

				scheduler.Counters.DemotesStarted++;

				return true;
			}

			// Children-first: the proxy stays resident until every child is
			// resident; it unloads one pass later (the overlap window).
			if (outgoingScratch.Count == 0)
			{
				// Nothing tracked underneath — the swap is already
				// materially done; commit the children immediately.
				scheduler.Counters.DemotesStarted++;
				scheduler.Counters.DemotesCompleted++;

				scheduler.Events.RaiseCellDemoted(pivotId);

				return true;
			}

			for (int i = 0; i < idScratch.Count; i++)
				EnqueueChildLoad(scheduler, idScratch[i]);

			scheduler.EnqueueTransitionMarker(StreamingOpKind.Demote, pivotId);

			RegisterTransition(
				pivotId,
				StreamingOpKind.Demote,
				false,
				idScratch,
				outgoingScratch,
				currentPass);

			scheduler.Counters.DemotesStarted++;

			return true;
		}

		private bool TryStartPromotion(
			StreamingCellId pivotId,
			StreamingScheduler scheduler,
			long currentPass)
		{
			// Related transitions never overlap: scopes are pivot subtrees.
			for (int i = 0; i < active.Count; i++)
				if (Related(active[i].Pivot, pivotId))
					return false;

			CollectTrackedSubtree(pivotId, false, scheduler, outgoingScratch);

			if (outgoingScratch.Count == 0)
			{
				// Nothing tracked underneath — not a swap, just a fresh
				// load through the normal desired-set path.
				return false;
			}

			idScratch.Clear();

			idScratch.Add(pivotId);

			if (mode == HlodTransitionMode.ProxyFirst)
			{
				// Memory-tight path: children leave before the proxy loads;
				// the proxy's load is held (IsSelectedForLoading) until the
				// drain completes.
				for (int i = 0; i < outgoingScratch.Count; i++)
					scheduler.CancelAndUnloadCellOrSubtree(outgoingScratch[i]);

				scheduler.EnqueueTransitionMarker(StreamingOpKind.Promote, pivotId);

				RegisterTransition(
					pivotId,
					StreamingOpKind.Promote,
					true,
					idScratch,
					outgoingScratch,
					currentPass);

				scheduler.Counters.PromotesStarted++;

				return true;
			}

			// Children-first: the proxy loads (normal desired-set path —
			// it is selected and desired) while the children stay resident;
			// they unload one pass after the proxy is resident.
			scheduler.EnqueueTransitionMarker(StreamingOpKind.Promote, pivotId);

			RegisterTransition(
				pivotId,
				StreamingOpKind.Promote,
				false,
				idScratch,
				outgoingScratch,
				currentPass);

			scheduler.Counters.PromotesStarted++;

			return true;
		}

		private void RegisterTransition(
			StreamingCellId pivotId,
			StreamingOpKind kind,
			bool awaitingUnload,
			List<StreamingCellId> pendingLoads,
			List<StreamingCellId> outgoing,
			long currentPass)
		{
			var transition = new ActiveTransition
			{
				Pivot = pivotId,
				Kind = kind,
				StartedPass = currentPass,
				AwaitingUnload = awaitingUnload,
				ReadyPass = -1,
			};

			for (int i = 0; i < pendingLoads.Count; i++)
				transition.PendingLoads.Add(pendingLoads[i]);

			for (int i = 0; i < outgoing.Count; i++)
				transition.Outgoing.Add(outgoing[i]);

			active.Add(transition);
		}

		private void EnqueueChildLoad(
			StreamingScheduler scheduler,
			StreamingCellId child)
		{
			if (!pyramid.Manifest.TryGet(child, out StreamingCellDescriptor descriptor))
				return;

			float distance;

			bool visible;

			if (candidateInfo.TryGetValue(child.Ordinal, out CellInterestInfo info))
			{
				distance = info.MinDistance;
				visible = info.Visible;
			}
			else
			{
				distance = MinDistance(child);
				visible = false;
			}

			scheduler.EnqueueLoadOp(in descriptor, distance, visible);
		}

		// ================================================================
		// Transition bookkeeping helpers
		// ================================================================

		private bool HasActivePivotFor(int ordinal)
		{
			for (int i = 0; i < active.Count; i++)
				if (active[i].Pivot.Ordinal == ordinal)
					return true;

			return false;
		}

		/// <summary>
		/// True when an in-flight transition's scope (its pivot subtree)
		/// overlaps the cell — the cell's own transition must wait.
		/// </summary>
		private bool HasRelatedActiveTransition(int ordinal)
		{
			var id = new StreamingCellId(ordinal);

			for (int i = 0; i < active.Count; i++)
				if (Related(active[i].Pivot, id))
					return true;

			return false;
		}

		private bool Related(StreamingCellId a, StreamingCellId b)
		{
			return a.Ordinal == b.Ordinal
				|| pyramid.IsAncestorOf(a, b)
				|| pyramid.IsAncestorOf(b, a);
		}

		private bool AnySelectedStrictDescendant(int ordinal)
		{
			var id = new StreamingCellId(ordinal);

			foreach (int selectedOrdinal in selected)
				if (pyramid.IsAncestorOf(id, new StreamingCellId(selectedOrdinal)))
					return true;

			return false;
		}

		private bool AnyCommittedStrictDescendant(int ordinal)
		{
			var id = new StreamingCellId(ordinal);

			foreach (int committedOrdinal in committed)
				if (pyramid.IsAncestorOf(id, new StreamingCellId(committedOrdinal)))
					return true;

			return false;
		}

		private void RemoveStrictDescendantsOf(int ordinal, HashSet<int> set)
		{
			var id = new StreamingCellId(ordinal);

			sortedScratch.Clear();

			foreach (int candidate in set)
				if (pyramid.IsAncestorOf(id, new StreamingCellId(candidate)))
					sortedScratch.Add(candidate);

			for (int i = 0; i < sortedScratch.Count; i++)
				set.Remove(sortedScratch[i]);
		}

		private void CollectTrackedSubtree(
			StreamingCellId pivotId,
			bool includeSelf,
			StreamingScheduler scheduler,
			List<StreamingCellId> destination)
		{
			destination.Clear();

			ordinalScratch.Clear();

			scheduler.FillTrackedOrdinals(ordinalScratch);

			for (int i = 0; i < ordinalScratch.Count; i++)
			{
				int ordinal = ordinalScratch[i];

				if (ordinal == pivotId.Ordinal)
				{
					if (includeSelf)
						destination.Add(pivotId);

					continue;
				}

				if (pyramid.IsAncestorOf(pivotId, new StreamingCellId(ordinal)))
					destination.Add(new StreamingCellId(ordinal));
			}
		}

		private bool AllResident(
			List<StreamingCellId> ids,
			StreamingScheduler scheduler)
		{
			for (int i = 0; i < ids.Count; i++)
			{
				if (!scheduler.TryGetTrackedState(ids[i], out CellState state))
					return false;

				if (state != CellState.Resident)
					return false;
			}

			return true;
		}

		private bool AnyTracked(
			List<StreamingCellId> ids,
			StreamingScheduler scheduler)
		{
			for (int i = 0; i < ids.Count; i++)
				if (scheduler.TryGetTrackedState(ids[i], out _))
					return true;

			return false;
		}

		private bool AllUntracked(
			List<StreamingCellId> ids,
			StreamingScheduler scheduler)
		{
			for (int i = 0; i < ids.Count; i++)
				if (scheduler.TryGetTrackedState(ids[i], out _))
					return false;

			return true;
		}
	}
}
