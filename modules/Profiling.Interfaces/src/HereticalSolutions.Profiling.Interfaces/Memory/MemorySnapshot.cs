using System;

namespace HereticalSolutions.Profiling.Memory
{
	/// <summary>
	/// A captured point-in-time heap snapshot.
	/// </summary>
	public struct MemorySnapshot
	{
		/// <summary>Human-readable snapshot name.</summary>
		public string Name;

		/// <summary>UTC timestamp of capture.</summary>
		public DateTime Timestamp;

		/// <summary>Total bytes on the managed heap at capture time.</summary>
		public long TotalHeapBytes;

		/// <summary>Total number of live objects at capture time. Zero when ClrMD is unavailable.</summary>
		public int ObjectCount;

		/// <summary>Memory stats at capture time.</summary>
		public MemoryStats Stats;
	}
}
