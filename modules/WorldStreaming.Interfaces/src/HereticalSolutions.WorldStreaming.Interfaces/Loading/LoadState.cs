namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// State of a load <see cref="IStreamingHandle"/>.
	/// </summary>
	public enum LoadState
	{
		/// <summary>Issued but not started yet.</summary>
		Queued = 0,

		/// <summary>Load in progress.</summary>
		Loading = 1,

		/// <summary>Content is ready; <see cref="IStreamingHandle.TryGetResult"/> is valid.</summary>
		Ready = 2,

		/// <summary>The load failed. <see cref="IStreamingHandle.TryGetResult"/> is never valid.</summary>
		Failed = 3,

		/// <summary>The load was cancelled. Idempotent terminal state.</summary>
		Cancelled = 4,
	}
}
