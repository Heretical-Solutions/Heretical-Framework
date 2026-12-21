using System;
using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Memory governor (spec §4.6): <see cref="IMemoryBudget"/> accounting
	/// (estimate-based reservations, runtime-measured refinement — decision
	/// Q4), a hard ceiling, and the eviction driver.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Reservations are made in manifest estimates before a load starts;
	/// when the loader reports a measured post-load cost the reservation is
	/// refined in place (<see cref="ReportMeasured"/>) and the
	/// estimate-vs-measured drift accumulates into <see cref="EstimateDriftBytes"/>
	/// (spec §8 gauge).
	/// </para>
	/// <para>
	/// Eviction: the scheduler collects eligible candidates per pass
	/// (grace timers, unload-radius hysteresis, HLOD transition protection
	/// and flag exemptions are applied there — pinned/interior/no-evict
	/// cells never leave under memory pressure), this governor orders them
	/// through the <see cref="IEvictionPolicy"/> and selects the eviction
	/// prefix: the steady-state tier (all grace-expired residents beyond
	/// every anchor's unload radius) plus, while the accounted residency
	/// exceeds the ceiling × headroom target or a load was refused by the
	/// ceiling this pass, as many policy-ordered pressure candidates as it
	/// takes to get under the target again (or to make room for the
	/// refused load).
	/// </para>
	/// <para>
	/// Governor trips are observable: the <see cref="CeilingTripped"/>
	/// event fires on every refused reservation and
	/// <see cref="TripCount"/> counts them (spec §4.6: a run that trips
	/// the ceiling every lap is a failure even if nothing crashes).
	/// </para>
	/// </remarks>
	public sealed class MemoryGovernor : IMemoryBudget
	{
		private readonly Dictionary<int, long> reservedBytes =
			new Dictionary<int, long>();

		private readonly Dictionary<int, long> accountedBytes =
			new Dictionary<int, long>();

		private readonly IMemoryEstimator estimator;

		private readonly IEvictionPolicy evictionPolicy;

		private long currentBytes;

		private long driftBytes;

		private long pendingDemandBytes;

		/// <param name="ceilingBytes">Hard cap in bytes.</param>
		/// <param name="estimator">
		/// Estimate/measure source. Defaults to manifest estimates
		/// (measurement unsupported).
		/// </param>
		/// <param name="evictionPolicy">
		/// Candidate ordering policy. Defaults to LRU + distance +
		/// not-visible-first.
		/// </param>
		/// <param name="headroomFactor">
		/// Fraction of the ceiling the eviction loop drives usage down to
		/// (default 0.9 — evict until CurrentBytes ≤ ceiling × headroom).
		/// Clamped to (0, 1].
		/// </param>
		public MemoryGovernor(
			long ceilingBytes,
			IMemoryEstimator estimator = null,
			IEvictionPolicy evictionPolicy = null,
			double headroomFactor = 0.9d)
		{
			if (ceilingBytes <= 0)
				throw new ArgumentOutOfRangeException(
					nameof(ceilingBytes),
					"[MemoryGovernor] Ceiling must be positive");

			CeilingBytes = ceilingBytes;

			this.estimator = estimator ?? new DefaultMemoryEstimator();

			this.evictionPolicy = evictionPolicy ?? new DefaultEvictionPolicy();

			if (headroomFactor <= 0d || headroomFactor > 1d)
				headroomFactor = 0.9d;

			HeadroomFactor = headroomFactor;
		}

		/// <inheritdoc/>
		public long CeilingBytes { get; }

		/// <inheritdoc/>
		public long CurrentBytes => currentBytes;

		/// <summary>
		/// Fraction of the ceiling the eviction loop targets (spec §4.6,
		/// default 0.9). Stored as double: float32 headroom factors are
		/// subject to runtime rounding differences (Mono evaluated
		/// 100 * 0.9f as 89.999…, truncating the target to 89 instead of 90
		/// and over-evicting — observed as an intermittent red
		/// SelectEvictions_HeadroomPrefix_StopsAtTarget under Unity while
		/// net8 evaluated 90.0). Double math is platform-consistent here.
		/// </summary>
		public double HeadroomFactor { get; }

		/// <summary>The eviction driver target in bytes.</summary>
		public long TargetBytes => (long)(CeilingBytes * HeadroomFactor);

		/// <summary>
		/// Estimate-vs-measured drift: (measured - estimated) summed over
		/// every measured residency so far (spec §8 gauge). Independent of
		/// later evictions — it records total observed drift, not the drift
		/// of the current resident set.
		/// </summary>
		public long EstimateDriftBytes => driftBytes;

		/// <summary>Total governor trips observed (spec §4.6 stats counter).</summary>
		public long TripCount { get; private set; }

		/// <summary>The estimate/measure source backing reservations.</summary>
		public IMemoryEstimator Estimator => estimator;

		/// <summary>Number of cells with an open reservation.</summary>
		public int ReservationCount => reservedBytes.Count;

		/// <inheritdoc/>
		public event Action<StreamingCellId> CeilingTripped;

		/// <summary>
		/// Manifest estimate for a cell, through the estimator
		/// (Stage 6 plumbing: reservations ride the estimator, not the raw
		/// descriptor field).
		/// </summary>
		public long Estimate(in StreamingCellDescriptor descriptor)
		{
			return estimator.Estimate(in descriptor);
		}

		/// <inheritdoc/>
		public bool TryReserve(long bytes, StreamingCellId forCell)
		{
			if (currentBytes + bytes > CeilingBytes)
			{
				TripCount++;

				// A refused load is memory pressure: the next eviction
				// drive tries to free enough to fit it.
				pendingDemandBytes += bytes;

				CeilingTripped?.Invoke(forCell);

				return false;
			}

			reservedBytes.TryGetValue(forCell.Ordinal, out long existing);

			reservedBytes[forCell.Ordinal] = existing + bytes;

			accountedBytes[forCell.Ordinal] = existing + bytes;

			currentBytes += bytes;

			return true;
		}

		/// <inheritdoc/>
		public void Release(long bytes, StreamingCellId forCell)
		{
			if (!reservedBytes.TryGetValue(forCell.Ordinal, out long existing))
				return;

			long remaining = existing - bytes;

			if (remaining <= 0)
			{
				reservedBytes.Remove(forCell.Ordinal);

				accountedBytes.Remove(forCell.Ordinal);
			}
			else
			{
				reservedBytes[forCell.Ordinal] = remaining;

				accountedBytes[forCell.Ordinal] = remaining;
			}

			currentBytes -= bytes;

			if (currentBytes < 0)
				currentBytes = 0;
		}

		/// <summary>
		/// Releases the cell's entire outstanding reservation, whatever
		/// amount is currently booked (estimate or refined measured value).
		/// Safe no-op when nothing is reserved.
		/// </summary>
		public void ReleaseAll(StreamingCellId forCell)
		{
			if (!reservedBytes.TryGetValue(forCell.Ordinal, out long existing))
				return;

			reservedBytes.Remove(forCell.Ordinal);

			accountedBytes.Remove(forCell.Ordinal);

			currentBytes -= existing;

			if (currentBytes < 0)
				currentBytes = 0;
		}

		/// <summary>
		/// Measured-delta refinement hook (Stage 6): asks the estimator for
		/// a measured post-load cost; when the backend can measure, the
		/// cell's reservation is refined in place (estimate → measured) and
		/// the delta accumulates into <see cref="EstimateDriftBytes"/>.
		/// Returns the accounted byte cost after refinement.
		/// </summary>
		public long ReportMeasured(
			in StreamingCellDescriptor descriptor,
			ILoadedContent content)
		{
			long measured = estimator.Measure(in descriptor, content);

			if (measured < 0
				|| !reservedBytes.TryGetValue(descriptor.Id.Ordinal, out long previous))
			{
				return accountedBytes.TryGetValue(descriptor.Id.Ordinal, out long accounted)
					? accounted
					: 0;
			}

			if (measured == previous)
				return previous;

			driftBytes += measured - previous;

			reservedBytes[descriptor.Id.Ordinal] = measured;

			accountedBytes[descriptor.Id.Ordinal] = measured;

			currentBytes += measured - previous;

			if (currentBytes < 0)
				currentBytes = 0;

			return measured;
		}

		/// <summary>
		/// Accounted (refined where measured, estimate otherwise) byte cost
		/// currently booked for the cell, or 0.
		/// </summary>
		public long GetAccountedBytes(StreamingCellId forCell)
		{
			return accountedBytes.TryGetValue(forCell.Ordinal, out long accounted)
				? accounted
				: 0;
		}

		// ================================================================
		// Eviction driver (spec §4.6: "evict until CurrentBytes ≤ ceiling × headroom")
		// ================================================================

		/// <summary>
		/// Consumes the per-pass memory pressure signal (called once per
		/// pass, before candidate collection).
		/// </summary>
		public void BeginPass()
		{
			pendingDemandBytes = 0;
		}

		/// <summary>
		/// Orders the collected candidates through the eviction policy and
		/// selects the eviction prefix (see the class remarks): the full
		/// steady-state tier, plus enough policy-ordered pressure
		/// candidates to get under the headroom target and/or fit the
		/// refused demand. Returns the number of leading candidates to
		/// evict; the caller unloads exactly that prefix in order (keeping
		/// the policy's order observable).
		/// </summary>
		public int SelectEvictions(List<EvictionCandidate> candidates)
		{
			if (candidates.Count == 0)
				return 0;

			evictionPolicy.OrderCandidates(candidates);

			long needBytes = pendingDemandBytes;

			if (currentBytes > TargetBytes)
			{
				long over = currentBytes - TargetBytes;

				if (over > needBytes)
					needBytes = over;
			}

			long freed = 0;

			int selected = 0;

			// Tier 1 (steady state): grace-expired residents beyond every
			// anchor's unload radius leave regardless of pressure (spec
			// §4.3 step 6) — the prefix continues through them even when
			// the headroom target is already met. Tier 2 (pressure): only
			// while bytes are actually needed (spec §4.6); the prefix stops
			// at the first in-radius candidate once the target is met.
			for (int i = 0; i < candidates.Count; i++)
			{
				EvictionCandidate candidate = candidates[i];

				if (candidate.WithinUnloadRadius && freed >= needBytes)
					break;

				freed += candidate.EstimatedBytes;

				selected++;
			}

			return selected;
		}
	}

	/// <summary>
	/// Default estimator: manifest estimates for reservation (decision Q4);
	/// measured refinement comes from the loader-reported
	/// <see cref="ILoadedContent.MeasuredBytes"/> (-1 = cannot measure,
	/// the reservation stays on the manifest estimate).
	/// </summary>
	public sealed class DefaultMemoryEstimator : IMemoryEstimator
	{
		/// <inheritdoc/>
		public long Estimate(in StreamingCellDescriptor descriptor)
		{
			return descriptor.EstimatedBytes;
		}

		/// <inheritdoc/>
		public long Measure(in StreamingCellDescriptor descriptor, ILoadedContent content)
		{
			return content != null ? content.MeasuredBytes : -1;
		}
	}
}
