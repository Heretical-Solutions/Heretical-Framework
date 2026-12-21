using System;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>Payload for <see cref="IVideoPlayer.StateChanged"/>.</summary>
	public sealed class VideoPlayerStateChangedEventArgs
		: EventArgs
	{
		public VideoPlayerStateChangedEventArgs(
			EVideoPlayerState previousState,
			EVideoPlayerState newState)
		{
			PreviousState = previousState;
			NewState = newState;
		}

		public EVideoPlayerState PreviousState { get; }

		public EVideoPlayerState NewState { get; }
	}
}
