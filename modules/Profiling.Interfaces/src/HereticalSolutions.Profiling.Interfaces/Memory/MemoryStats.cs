namespace HereticalSolutions.Profiling.Memory
{
	/// <summary>
	/// A point-in-time reading of process memory statistics.
	/// </summary>
	public struct MemoryStats
	{
		/// <summary>Total bytes allocated by the process (managed + native).</summary>
		public long TotalAllocatedBytes;

		/// <summary>Total bytes reserved by the process.</summary>
		public long TotalReservedBytes;

		/// <summary>Bytes used by the Mono managed heap.</summary>
		public long MonoHeapBytes;

		/// <summary>Number of Gen 0 GC collections since process start.</summary>
		public int Gen0Collections;

		/// <summary>Number of Gen 1 GC collections since process start.</summary>
		public int Gen1Collections;

		/// <summary>Number of Gen 2 GC collections since process start.</summary>
		public int Gen2Collections;
	}
}
