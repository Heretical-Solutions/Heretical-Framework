using System;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>Payload for <see cref="IVideoPlayer.Loaded"/>.</summary>
	public sealed class VideoLoadedEventArgs
		: EventArgs
	{
		public VideoLoadedEventArgs(
			VideoSource source,
			TimeSpan duration,
			int videoWidth,
			int videoHeight)
		{
			Source = source;
			Duration = duration;
			VideoWidth = videoWidth;
			VideoHeight = videoHeight;
		}

		public VideoSource Source { get; }

		public TimeSpan Duration { get; }

		public int VideoWidth { get; }

		public int VideoHeight { get; }
	}
}
