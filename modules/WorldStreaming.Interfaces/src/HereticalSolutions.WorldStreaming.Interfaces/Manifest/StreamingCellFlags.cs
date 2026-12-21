using System;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Per-cell behavior flags of the baked world description.
	/// </summary>
	[Flags]
	public enum StreamingCellFlags
	{
		/// <summary>No special behavior.</summary>
		None = 0,

		/// <summary>
		/// Pinned cells are exempt from eviction and never unloaded by the
		/// orchestrator (regardless of distance/hysteresis).
		/// </summary>
		Pinned = 1 << 0,

		/// <summary>
		/// Interior cells (interiors are streamed only while an anchor is
		/// inside the cell's own bounds; exterior anchors do not contribute
		/// them to the desired set — decision Q5).
		/// </summary>
		Interior = 1 << 1,

		/// <summary>Exempt from memory-governor eviction.</summary>
		NoEvict = 1 << 2,
	}
}
