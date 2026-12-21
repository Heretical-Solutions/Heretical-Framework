using System.Collections.Generic;

namespace HereticalSolutions.Profiling.Memory
{
	/// <summary>
	/// Provides memory statistics polling, heap snapshot capture, and snapshot
	/// comparison. Attached to an <see cref="IProfilerSession"/> as an optional
	/// component.
	/// </summary>
	public interface IMemoryProfiler
	{
		/// <summary>
		/// Current memory statistics (polled on each call).
		/// </summary>
		MemoryStats CurrentStats { get; }

		/// <summary>
		/// All captured snapshots, in chronological order.
		/// </summary>
		IReadOnlyList<MemorySnapshot> Snapshots { get; }

		/// <summary>
		/// Captures a heap snapshot. On Mono with ClrMD enabled, performs a
		/// full heap walk. Otherwise captures Unity-level stats only.
		/// </summary>
		/// <param name="name">Optional human-readable snapshot name.</param>
		/// <returns>The captured snapshot.</returns>
		MemorySnapshot CaptureSnapshot(
			string name = null);

		/// <summary>
		/// Computes the difference between two snapshots.
		/// </summary>
		MemorySnapshotDiff CompareSnapshots(
			MemorySnapshot baseline,
			MemorySnapshot compared);

		/// <summary>
		/// Returns per-type heap statistics. Requires ClrMD; returns an empty
		/// list when ClrMD is unavailable.
		/// </summary>
		IReadOnlyList<TypeStatistic> GetTypeStatistics();
	}
}
