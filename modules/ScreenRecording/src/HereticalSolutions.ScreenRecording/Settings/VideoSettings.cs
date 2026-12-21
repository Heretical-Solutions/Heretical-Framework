namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Concrete <see cref="IVideoSettings"/> with sensible debugging-first defaults.
	/// </summary>
	public sealed class VideoSettings
		: IVideoSettings
	{
		public VideoCodec Codec { get; set; }

		public int FrameRate { get; set; }

		public Resolution Resolution { get; set; }

		public int DisplayIndex { get; set; }

		public bool CaptureCursor { get; set; }

		public CaptureRegion CaptureRegion { get; set; }

		public VideoSettings()
		{
			Codec = VideoCodec.VP9;
			FrameRate = 30;
			Resolution = Resolution.HD1080;
			DisplayIndex = 0;
			CaptureCursor = true;
			CaptureRegion = CaptureRegion.FullScreen;
		}

		public static VideoSettings CreateDefault()
		{
			return new VideoSettings();
		}

		public static VideoSettings CreateHighQuality()
		{
			return new VideoSettings
			{
				Codec = VideoCodec.AV1,
				FrameRate = 60,
				Resolution = Resolution.HD1080,
			};
		}

		public static VideoSettings CreatePerformance()
		{
			return new VideoSettings
			{
				Codec = VideoCodec.VP9,
				FrameRate = 30,
				Resolution = Resolution.HD720,
			};
		}
	}
}
