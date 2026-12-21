namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// A pluggable backend that receives marker lifecycle events. Backends
	/// forward profiling data to external systems (Tracy, Unity Profiler) or
	/// collect it in-process (aggregate). Multiple backends can be active
	/// simultaneously on the same session.
	/// </summary>
	public interface IProfilerBackend
	{
		/// <summary>
		/// Human-readable backend name (e.g. <c>"Tracy"</c>, <c>"UnityProfiler"</c>,
		/// <c>"Aggregate"</c>).
		/// </summary>
		string BackendName { get; }

		/// <summary>
		/// Whether this backend is currently functional. A backend may be
		/// present but unavailable (e.g. Tracy native library failed to load).
		/// The session skips unavailable backends when forwarding events.
		/// </summary>
		bool IsAvailable { get; }

		/// <summary>
		/// Called when a marker scope begins.
		/// </summary>
		/// <param name="marker">The marker that was begun.</param>
		void OnMarkerBegin(
			IProfilingMarker marker);

		/// <summary>
		/// Called when a marker scope ends.
		/// </summary>
		/// <param name="marker">The marker that was ended.</param>
		/// <param name="elapsedMs">Elapsed time for this scope, in milliseconds.</param>
		/// <param name="allocatedBytes">GC bytes allocated during this scope.</param>
		void OnMarkerEnd(
			IProfilingMarker marker,
			double elapsedMs,
			long allocatedBytes);

		/// <summary>
		/// Called when the owning session ends a frame. Backends that batch
		/// per-frame data should flush here.
		/// </summary>
		/// <param name="session">The session that ended the frame.</param>
		void OnFrameEnd(
			IProfilerSession session);
	}
}
