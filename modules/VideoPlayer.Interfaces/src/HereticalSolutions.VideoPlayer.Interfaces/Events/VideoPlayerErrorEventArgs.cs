using System;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>Payload for <see cref="IVideoPlayer.ErrorOccurred"/>.</summary>
	public sealed class VideoPlayerErrorEventArgs
		: EventArgs
	{
		public VideoPlayerErrorEventArgs(
			string message,
			bool isFatal,
			Exception exception = null)
		{
			Message = message;
			IsFatal = isFatal;
			Exception = exception;
		}

		public string Message { get; }

		/// <summary>
		/// Fatal errors transition the player to <see cref="EVideoPlayerState.Failed"/>;
		/// non-fatal errors are informational (e.g. a reconnect attempt, a dropped
		/// subtitle stream) and leave the state unchanged.
		/// </summary>
		public bool IsFatal { get; }

		public Exception Exception { get; }
	}
}
