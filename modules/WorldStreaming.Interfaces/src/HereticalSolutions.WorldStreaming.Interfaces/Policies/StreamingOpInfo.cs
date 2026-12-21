using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// One pending/executable streaming operation fed to the scoring
	/// function. Pure scheduling view — no loader state.
	/// </summary>
	public readonly struct StreamingOpInfo
	{
		/// <summary>Operation kind.</summary>
		public readonly StreamingOpKind Kind;

		/// <summary>Target cell.</summary>
		public readonly StreamingCellId Cell;

		/// <summary>Unsigned distance from the nearest anchor to the cell's bounds.</summary>
		public readonly float DistanceToNearestAnchor;

		/// <summary>True when any anchor's volume intersects the cell's bounds.</summary>
		public readonly bool Visible;

		/// <summary>Estimated byte cost of the cell's content.</summary>
		public readonly long EstimatedBytes;

		/// <summary>Number of consecutive passes this cell has stayed in the desired set.</summary>
		public readonly int ConsecutiveDesiredPasses;

		public StreamingOpInfo(
			StreamingOpKind kind,
			StreamingCellId cell,
			float distanceToNearestAnchor,
			bool visible,
			long estimatedBytes,
			int consecutiveDesiredPasses)
		{
			Kind = kind;
			Cell = cell;
			DistanceToNearestAnchor = distanceToNearestAnchor;
			Visible = visible;
			EstimatedBytes = estimatedBytes;
			ConsecutiveDesiredPasses = consecutiveDesiredPasses;
		}
	}

	/// <summary>
	/// Kind of a scheduled streaming operation.
	/// </summary>
	public enum StreamingOpKind
	{
		/// <summary>Load a cell's content.</summary>
		Load = 0,

		/// <summary>Unload a resident cell's content.</summary>
		Unload = 1,

		/// <summary>Promote: child level → parent level residency.</summary>
		Promote = 2,

		/// <summary>Demote: parent level → children level residency.</summary>
		Demote = 3,
	}
}
