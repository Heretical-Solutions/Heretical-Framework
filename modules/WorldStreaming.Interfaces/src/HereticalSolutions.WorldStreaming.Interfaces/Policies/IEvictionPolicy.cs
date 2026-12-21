using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// One eviction candidate fed to <see cref="IEvictionPolicy.OrderCandidates"/>.
	/// </summary>
	public readonly struct EvictionCandidate
	{
		/// <summary>Resident cell eligible for eviction.</summary>
		public readonly StreamingCellId Cell;

		/// <summary>Pass index when the cell was last in the desired set.</summary>
		public readonly long LastNeededPass;

		/// <summary>Scheduling priority carried by the resident.</summary>
		public readonly LoadPriority Priority;

		/// <summary>Estimated byte cost released by evicting the cell.</summary>
		public readonly long EstimatedBytes;

		/// <summary>Distance from the nearest anchor to the cell's bounds.</summary>
		public readonly float DistanceToNearestAnchor;

		/// <summary>True when any anchor's volume currently sees the cell.</summary>
		public readonly bool Visible;

		/// <summary>
		/// True when the cell is inside at least one anchor's unload radius
		/// (steady-state eviction tier requires being beyond ALL unload
		/// radii; under memory pressure in-radius cells become evictable
		/// through the policy — spec §4.6).
		/// </summary>
		public readonly bool WithinUnloadRadius;

		/// <summary>
		/// Stage 2–5 constructor: no spatial context — treated as beyond
		/// every unload radius, at unknown (maximal) distance, invisible.
		/// </summary>
		public EvictionCandidate(
			StreamingCellId cell,
			long lastNeededPass,
			LoadPriority priority,
			long estimatedBytes)
		{
			Cell = cell;
			LastNeededPass = lastNeededPass;
			Priority = priority;
			EstimatedBytes = estimatedBytes;
			DistanceToNearestAnchor = float.MaxValue;
			Visible = false;
			WithinUnloadRadius = false;
		}

		/// <summary>
		/// Full constructor with the spatial/visibility context the
		/// scheduler collects during a pass.
		/// </summary>
		public EvictionCandidate(
			StreamingCellId cell,
			long lastNeededPass,
			LoadPriority priority,
			long estimatedBytes,
			float distanceToNearestAnchor,
			bool visible,
			bool withinUnloadRadius)
		{
			Cell = cell;
			LastNeededPass = lastNeededPass;
			Priority = priority;
			EstimatedBytes = estimatedBytes;
			DistanceToNearestAnchor = distanceToNearestAnchor;
			Visible = visible;
			WithinUnloadRadius = withinUnloadRadius;
		}
	}

	/// <summary>
	/// Replaceable eviction policy (spec §4.6): decides which eligible
	/// residents leave first (LRU + priority default). Pinned/interior
	/// exemption is handled by flags before this policy runs.
	/// </summary>
	public interface IEvictionPolicy
	{
		/// <summary>
		/// True when the candidate may be evicted (e.g. invisible-but-in-radius
		/// cells are allowed after a grace period by the default policy).
		/// </summary>
		bool CanEvict(in EvictionCandidate candidate, long currentPass);

		/// <summary>
		/// Reorders candidates into eviction order (first = evicted first).
		/// Default: LRU-first, then lower priority, then cell id ordinal.
		/// </summary>
		void OrderCandidates(List<EvictionCandidate> candidates);
	}
}
