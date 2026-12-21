namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// In-process aggregate backend. Always available. Serves as the fallback
	/// when no external backend (Tracy, Unity Profiler) is active, and always
	/// runs alongside external backends to provide data for the in-process
	/// visualization overlay.
	/// </summary>
	/// <remarks>
	/// This backend is a no-op for event forwarding — the marker itself already
	/// accumulates aggregate data. The backend exists so that
	/// <see cref="IProfilerSession.Backends"/> always has at least one entry,
	/// and to provide a consistent interface for the visualization layer.
	/// </remarks>
	public sealed class AggregateBackend
		: IProfilerBackend
	{
		/// <inheritdoc/>
		public string BackendName => "Aggregate";

		/// <inheritdoc/>
		public bool IsAvailable => true;

		/// <inheritdoc/>
		public void OnMarkerBegin(
			IProfilingMarker marker)
		{
			// No-op: the marker itself accumulates data.
		}

		/// <inheritdoc/>
		public void OnMarkerEnd(
			IProfilingMarker marker,
			double elapsedMs,
			long allocatedBytes)
		{
			// No-op: the marker itself accumulates data.
		}

		/// <inheritdoc/>
		public void OnFrameEnd(
			IProfilerSession session)
		{
			// No-op: the frame history buffer is managed by the session.
		}
	}
}
