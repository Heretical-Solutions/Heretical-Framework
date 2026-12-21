namespace HereticalSolutions.Profiling.Memory
{
	/// <summary>
	/// The computed difference between two memory snapshots.
	/// </summary>
	public struct MemorySnapshotDiff
	{
		/// <summary>Change in total heap bytes (positive = growth).</summary>
		public long HeapBytesDelta;

		/// <summary>Change in live object count (positive = growth).</summary>
		public int ObjectCountDelta;

		/// <summary>Change in Mono heap bytes.</summary>
		public long MonoHeapBytesDelta;

		/// <summary>Elapsed time between the two snapshots.</summary>
		public System.TimeSpan Elapsed;
	}
}
