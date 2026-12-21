using System;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>Payload for <see cref="IVideoPlayer.VideoTrackChanged"/> (dimensions changed mid-stream).</summary>
	public sealed class VideoTrackChangedEventArgs
		: EventArgs
	{
		public VideoTrackChangedEventArgs(
			int width,
			int height)
		{
			Width = width;
			Height = height;
		}

		public int Width { get; }

		public int Height { get; }
	}
}
