using System;
using System.Collections.Generic;

namespace HereticalSolutions.Profiling.Memory
{
	/// <summary>
	/// Engine-independent memory profiler backed by the .NET garbage collector.
	/// Implements the <see cref="IMemoryProfiler"/> contracts: current memory
	/// statistics polling, heap snapshot capture, and snapshot comparison.
	/// </summary>
	/// <remarks>
	/// Statistics come from BCL garbage-collection counters: cumulative managed
	/// allocations (<see cref="GC.GetTotalAllocatedBytes"/>), current managed-heap
	/// bytes (<see cref="GC.GetTotalMemory(bool)"/>), and per-generation collection
	/// counts (<see cref="GC.CollectionCount(int)"/>). Process-wide reserved bytes
	/// have no BCL source and are reported as zero. Live-object counts and per-type
	/// heap statistics require a CLR heap walk that this implementation does not
	/// perform, so <see cref="MemorySnapshot.ObjectCount"/> stays zero and
	/// <see cref="GetTypeStatistics"/> returns an empty list — the degradation the
	/// contracts define for an unavailable heap walk. Snapshot capture and the
	/// snapshot list are thread-safe; statistics polling and snapshot comparison
	/// are stateless.
	/// </remarks>
	public sealed class MemoryProfiler
		: IMemoryProfiler
	{
		private readonly List<MemorySnapshot> snapshots;
		private readonly object syncRoot = new object();

		/// <summary>
		/// Initializes a new memory profiler with an empty snapshot history.
		/// </summary>
		public MemoryProfiler()
		{
			snapshots = new List<MemorySnapshot>();
		}

		/// <summary>
		/// Current memory statistics, polled from the garbage collector on each call.
		/// </summary>
		public MemoryStats CurrentStats => PollStats();

		/// <summary>
		/// All captured snapshots, in chronological order. The returned list is an
		/// independent copy that is safe to enumerate while further captures run on
		/// other threads; later captures are not reflected in an already-returned
		/// list.
		/// </summary>
		public IReadOnlyList<MemorySnapshot> Snapshots
		{
			get
			{
				lock (syncRoot)
				{
					return snapshots.ToArray();
				}
			}
		}

		/// <summary>
		/// Captures a heap snapshot: the current statistics plus the managed-heap
		/// byte count at capture time. The live-object count stays zero because no
		/// CLR heap walk is performed.
		/// </summary>
		/// <param name="name">
		/// Optional human-readable snapshot name; when null, the snapshot receives
		/// the sequential default name "Snapshot {n}".
		/// </param>
		/// <returns>The captured snapshot.</returns>
		public MemorySnapshot CaptureSnapshot(
			string name = null)
		{
			MemoryStats stats = PollStats();

			lock (syncRoot)
			{
				var snapshot = new MemorySnapshot
				{
					Name = name ?? $"Snapshot {snapshots.Count + 1}",
					Timestamp = DateTime.UtcNow,
					TotalHeapBytes = stats.MonoHeapBytes,
					ObjectCount = 0,
					Stats = stats,
				};

				snapshots.Add(snapshot);
				return snapshot;
			}
		}

		/// <summary>
		/// Computes the difference between two snapshots: heap-byte, object-count,
		/// and managed-heap-byte deltas plus the elapsed time between captures.
		/// </summary>
		/// <param name="baseline">The earlier snapshot.</param>
		/// <param name="compared">The later snapshot.</param>
		/// <returns>The computed difference.</returns>
		public MemorySnapshotDiff CompareSnapshots(
			MemorySnapshot baseline,
			MemorySnapshot compared)
		{
			return new MemorySnapshotDiff
			{
				HeapBytesDelta = compared.TotalHeapBytes - baseline.TotalHeapBytes,
				ObjectCountDelta = compared.ObjectCount - baseline.ObjectCount,
				MonoHeapBytesDelta =
					compared.Stats.MonoHeapBytes - baseline.Stats.MonoHeapBytes,
				Elapsed = compared.Timestamp - baseline.Timestamp,
			};
		}

		/// <summary>
		/// Per-type heap statistics. Requires a CLR heap walk that this
		/// engine-independent implementation does not perform, so the result is
		/// always an empty list.
		/// </summary>
		/// <returns>An empty list.</returns>
		public IReadOnlyList<TypeStatistic> GetTypeStatistics()
		{
			return Array.Empty<TypeStatistic>();
		}

		private static MemoryStats PollStats()
		{
			return new MemoryStats
			{
				TotalAllocatedBytes = GC.GetTotalAllocatedBytes(),
				TotalReservedBytes = 0,
				MonoHeapBytes = GC.GetTotalMemory(false),
				Gen0Collections = GC.CollectionCount(0),
				Gen1Collections = GC.CollectionCount(1),
				Gen2Collections = GC.CollectionCount(2),
			};
		}
	}
}