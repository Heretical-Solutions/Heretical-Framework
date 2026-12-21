using System;

namespace HereticalSolutions.VideoPlayer.Internal
{
	/// <summary>Mutable stats implementation backing <see cref="IVideoPlayerStats"/>.</summary>
	public sealed class VideoPlayerStatsImpl
		: IVideoPlayerStats
	{
		private readonly FrameRateMeter frameRateMeter;

		private long framesPresented;

		private long framesDropped;

		private TimeSpan playTime;

		private long bufferBytes;

		public VideoPlayerStatsImpl(
			FrameRateMeter frameRateMeter)
		{
			this.frameRateMeter = frameRateMeter;
		}

		public long FramesPresented => framesPresented;

		public long FramesDropped => framesDropped;

		public TimeSpan PlayTime => playTime;

		public float MeasuredFrameRate => frameRateMeter.MeasuredRate;

		public long BufferBytes => bufferBytes;

		public void RecordFramePresented()
		{
			framesPresented++;
		}

		public void RecordFrameDropped()
		{
			framesDropped++;
		}

		public void AddPlayTime(TimeSpan delta)
		{
			playTime += delta;
		}

		public void SetBufferBytes(long bytes)
		{
			bufferBytes = bytes;
		}

		public void ResetSession()
		{
			framesPresented = 0;

			framesDropped = 0;

			playTime = TimeSpan.Zero;

			bufferBytes = 0;

			frameRateMeter.Reset();
		}
	}
}
