using System.Collections.Generic;

namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// A point-in-time immutable snapshot of all marker data for a single frame.
	/// </summary>
	public struct FrameSnapshot
	{
		/// <summary>Frame number (monotonically increasing).</summary>
		public int FrameNumber;

		/// <summary>Total wall-clock time for this frame, in milliseconds.</summary>
		public double FrameTimeMs;

		/// <summary>Per-marker data recorded during this frame.</summary>
		public IReadOnlyList<MarkerSnapshot> Markers;
	}
}
