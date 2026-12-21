using System.Collections.Generic;

namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// A point-in-time immutable snapshot of an entire profiling session.
	/// Returned by <see cref="IProfilerSession.Snapshot"/>. Does not disturb
	/// ongoing measurement.
	/// </summary>
	public sealed class ProfilingSnapshot
	{
		/// <summary>
		/// Per-marker snapshots, keyed by marker name.
		/// </summary>
		public IReadOnlyDictionary<string, MarkerSnapshot> Markers { get; }

		/// <summary>
		/// The frame number at the time of the snapshot.
		/// </summary>
		public int FrameNumber { get; }

		/// <summary>
		/// Total wall-clock time of the current (incomplete) frame, in milliseconds.
		/// </summary>
		public double CurrentFrameTimeMs { get; }

		/// <summary>
		/// Initializes a new snapshot.
		/// </summary>
		public ProfilingSnapshot(
			IReadOnlyDictionary<string, MarkerSnapshot> markers,
			int frameNumber,
			double currentFrameTimeMs)
		{
			Markers = markers;
			FrameNumber = frameNumber;
			CurrentFrameTimeMs = currentFrameTimeMs;
		}
	}
}
