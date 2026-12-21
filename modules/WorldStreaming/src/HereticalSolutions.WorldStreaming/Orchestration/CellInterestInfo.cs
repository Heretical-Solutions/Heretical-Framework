namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// One desired-set candidate with its per-pass interest data: whether it
	/// is desired, the distance to the nearest anchor, and whether any
	/// anchor's volume sees it.
	/// </summary>
	public readonly struct CellInterestInfo
	{
		/// <summary>Baked descriptor of the candidate cell.</summary>
		public readonly StreamingCellDescriptor Descriptor;

		/// <summary>True when the cell is in the pass's desired set.</summary>
		public readonly bool Desired;

		/// <summary>
		/// Unsigned distance from the nearest anchor to the cell's bounds
		/// (0 when inside/contained). <c>float.MaxValue</c> when no anchor
		/// was evaluated.
		/// </summary>
		public readonly float MinDistance;

		/// <summary>True when at least one anchor's volume intersects the cell.</summary>
		public readonly bool Visible;

		public CellInterestInfo(
			in StreamingCellDescriptor descriptor,
			bool desired,
			float minDistance,
			bool visible)
		{
			Descriptor = descriptor;
			Desired = desired;
			MinDistance = minDistance;
			Visible = visible;
		}
	}
}
