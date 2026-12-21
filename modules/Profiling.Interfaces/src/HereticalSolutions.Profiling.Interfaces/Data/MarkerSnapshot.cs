namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// A point-in-time immutable snapshot of a single marker's aggregate data.
	/// </summary>
	public struct MarkerSnapshot
	{
		/// <summary>Marker name.</summary>
		public string Name;

		/// <summary>Marker category (empty string when uncategorized).</summary>
		public string Category;

		/// <summary>Total accumulated time in milliseconds.</summary>
		public double TotalElapsedMs;

		/// <summary>Total number of completed scopes.</summary>
		public long TotalCalls;

		/// <summary>Elapsed time in the current frame, in milliseconds.</summary>
		public double CurrentFrameElapsedMs;

		/// <summary>Completed scopes in the current frame.</summary>
		public long CurrentFrameCalls;

		/// <summary>Elapsed time in the last completed frame, in milliseconds.</summary>
		public double LastFrameElapsedMs;

		/// <summary>Completed scopes in the last completed frame.</summary>
		public long LastFrameCalls;

		/// <summary>Total GC bytes allocated across all scopes.</summary>
		public long TotalAllocatedBytes;

		/// <summary>GC bytes allocated in the current frame.</summary>
		public long CurrentFrameAllocatedBytes;

		/// <summary>GC bytes allocated in the last completed frame.</summary>
		public long LastFrameAllocatedBytes;

		/// <summary>
		/// Average time per call across all history, in milliseconds.
		/// Zero when no calls have been recorded.
		/// </summary>
		public readonly double AverageMs =>
			TotalCalls > 0
				? TotalElapsedMs / TotalCalls
				: 0.0;
	}
}
