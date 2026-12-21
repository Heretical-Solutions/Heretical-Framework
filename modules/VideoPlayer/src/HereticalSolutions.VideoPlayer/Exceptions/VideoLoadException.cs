using System;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>Thrown when <see cref="IVideoPlayer.LoadAsync"/> fails (the player enters <see cref="EVideoPlayerState.Failed"/>).</summary>
	public sealed class VideoLoadException
		: Exception
	{
		public VideoLoadException(
			string message,
			Exception innerException = null)
			: base(message, innerException)
		{
		}
	}
}
