namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// Factory for creating configured <see cref="IProfilerSession"/> instances.
	/// </summary>
	public static class ProfilerSessionFactory
	{
		/// <summary>
		/// Creates a new session with default settings. Registers the
		/// aggregate backend, which provides the in-process profiling data.
		/// </summary>
		/// <remarks>
		/// Additional backends are not registered by this factory; add them
		/// explicitly via <see cref="IProfilerSession.AddBackend"/>.
		/// </remarks>
		/// <param name="frameHistoryCapacity">
		/// Maximum number of frames to retain in the ring buffer. Default 120
		/// (2 seconds at 60 fps).
		/// </param>
		/// <returns>A new profiler session.</returns>
		public static IProfilerSession Create(
			int frameHistoryCapacity = 120)
		{
			var session = new ProfilerSession(frameHistoryCapacity);

			// Aggregate — always available, provides data for the in-process overlay
			session.AddBackend(new AggregateBackend());

			return session;
		}

		/// <summary>
		/// Creates a new session with no backends registered. Backends must be
		/// added manually via <see cref="IProfilerSession.AddBackend"/>.
		/// </summary>
		/// <param name="frameHistoryCapacity">
		/// Maximum number of frames to retain in the ring buffer.
		/// </param>
		/// <returns>A new profiler session with no backends.</returns>
		public static IProfilerSession CreateBare(
			int frameHistoryCapacity = 120)
		{
			return new ProfilerSession(frameHistoryCapacity);
		}
	}
}