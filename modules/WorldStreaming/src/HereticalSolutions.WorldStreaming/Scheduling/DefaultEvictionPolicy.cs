using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Default eviction policy (spec §4.6 / Stage 6): eviction candidates
	/// are ordered by LRU first (least-recently-needed leaves first), then
	/// farther-from-anchor first, then not-visible-first, then lower
	/// priority first, then cell id ordinal (deterministic). Grace expiry
	/// (<see cref="CanEvict"/>) is unchanged from earlier stages: a cell
	/// becomes evictable only after it survived <c>gracePasses</c>
	/// consecutive undesired passes.
	/// </summary>
	public sealed class DefaultEvictionPolicy : IEvictionPolicy
	{
		private readonly long gracePasses;

		/// <param name="gracePasses">
		/// Consecutive undesired passes a cell survives before it becomes
		/// evictable (evicted on the grace+1-th undesired pass).
		/// </param>
		public DefaultEvictionPolicy(long gracePasses = 2)
		{
			this.gracePasses = gracePasses < 0 ? 0 : gracePasses;
		}

		/// <inheritdoc/>
		public bool CanEvict(in EvictionCandidate candidate, long currentPass)
		{
			return currentPass - candidate.LastNeededPass > gracePasses;
		}

		/// <inheritdoc/>
		public void OrderCandidates(List<EvictionCandidate> candidates)
		{
			candidates.Sort(Compare);
		}

		private static int Compare(EvictionCandidate a, EvictionCandidate b)
		{
			// LRU first: the older the last-needed pass, the earlier it leaves.
			int byPass = a.LastNeededPass.CompareTo(b.LastNeededPass);

			if (byPass != 0)
				return byPass;

			// Then farther-from-anchor first.
			int byDistance = b.DistanceToNearestAnchor.CompareTo(a.DistanceToNearestAnchor);

			if (byDistance != 0)
				return byDistance;

			// Then not-visible first.
			int byVisibility = a.Visible.CompareTo(b.Visible);

			if (byVisibility != 0)
				return byVisibility;

			// Then lower priority first (higher priority survives longer).
			int byPriority = ((int)a.Priority).CompareTo((int)b.Priority);

			if (byPriority != 0)
				return byPriority;

			// Deterministic tie-break.
			return a.Cell.Ordinal.CompareTo(b.Cell.Ordinal);
		}
	}
}
