using System;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>Payload for <see cref="IVideoPlayer.FramePresented"/>.</summary>
	public sealed class FramePresentedEventArgs
		: EventArgs
	{
		public FramePresentedEventArgs(
			long frameNumber,
			bool loopRestarted)
		{
			FrameNumber = frameNumber;
			LoopRestarted = loopRestarted;
		}

		/// <summary>Monotonic frame number; +1 per presented frame.</summary>
		public long FrameNumber { get; }

		/// <summary>
		/// True on the first presented frame after an automatic loop restart,
		/// so consumers can resync effects if needed.
		/// </summary>
		public bool LoopRestarted { get; }
	}
}
