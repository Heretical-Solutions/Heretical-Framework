namespace HereticalSolutions.Profiling.Memory
{
	/// <summary>
	/// Per-type heap statistics from a ClrMD heap walk.
	/// </summary>
	public struct TypeStatistic
	{
		/// <summary>Fully qualified type name.</summary>
		public string TypeName;

		/// <summary>Number of live instances.</summary>
		public int Count;

		/// <summary>Total bytes consumed by all instances.</summary>
		public long TotalSizeBytes;

		/// <summary>Average bytes per instance.</summary>
		public readonly long AverageSizeBytes =>
			Count > 0
				? TotalSizeBytes / Count
				: 0;
	}
}
