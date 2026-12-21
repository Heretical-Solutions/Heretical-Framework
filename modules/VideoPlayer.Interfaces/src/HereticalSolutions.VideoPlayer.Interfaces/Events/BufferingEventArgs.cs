using System;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>Payload for <see cref="IVideoPlayer.Buffering"/> (network streams).</summary>
	public sealed class BufferingEventArgs
		: EventArgs
	{
		public BufferingEventArgs(
			float progress)
		{
			Progress = progress;
		}

		/// <summary>Buffer fill progress, 0..1.</summary>
		public float Progress { get; }
	}
}
