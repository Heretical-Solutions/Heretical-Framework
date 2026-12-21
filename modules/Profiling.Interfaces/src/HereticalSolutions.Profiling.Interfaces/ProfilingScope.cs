namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// Lightweight struct scope returned by <see cref="IProfilingMarker.BeginUnboxed"/>
	/// and <see cref="IProfilingMarker.BeginLightweightUnboxed"/>. Those overloads
	/// return this struct by value, so callers avoid the heap boxing that the
	/// <see cref="IProfilingScope"/> interface return path of
	/// <see cref="IProfilingMarker.Begin"/> incurs on every call. Disposing ends
	/// the timed scope and records elapsed time and GC allocation on the parent
	/// marker through the internal <see cref="IProfilingScopeRecorder"/> seam.
	/// Idempotent — double-dispose is safe.
	/// </summary>
	public struct ProfilingScope
		: IProfilingScope
	{
		private IProfilingScopeRecorder recorder;
		private long startTimestamp;
		private long startAllocBytes;

		internal ProfilingScope(
			IProfilingScopeRecorder recorder,
			long startTimestamp,
			long startAllocBytes)
		{
			this.recorder = recorder;
			this.startTimestamp = startTimestamp;
			this.startAllocBytes = startAllocBytes;
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (startTimestamp == 0 || recorder == null)
				return;

			long endTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
			long endAllocBytes = System.GC.GetAllocatedBytesForCurrentThread();

			recorder.RecordScope(
				endTimestamp - startTimestamp,
				endAllocBytes - startAllocBytes);

			startTimestamp = 0;
			recorder = null;
		}
	}
}