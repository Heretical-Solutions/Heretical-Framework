namespace HereticalSolutions.VideoPlayer.Factories
{
	/// <summary>
	/// Core-side factory entry points. Engine and host integrations add
	/// adapter creation and capability probing on top of these entry points.
	/// </summary>
	public static class VideoPlayerFactory
	{
		/// <summary>
		/// Creates a player over the given backend. Tests pass a
		/// <see cref="Internal.MockVideoPlayerBackend"/>; production passes the
		/// LibVLC decode backend.
		/// </summary>
		public static IVideoPlayer Create(
			IVideoPlayerBackend backend,
			VideoPlayerConfiguration configuration = null)
		{
			return new VideoPlayer(
				backend,
				configuration ?? VideoPlayerConfiguration.Default());
		}
	}
}
