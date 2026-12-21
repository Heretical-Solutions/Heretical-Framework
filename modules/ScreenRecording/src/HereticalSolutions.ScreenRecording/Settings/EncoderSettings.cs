namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Concrete <see cref="IEncoderSettings"/> with debugging-first defaults.
	/// </summary>
	public sealed class EncoderSettings
		: IEncoderSettings
	{
		public EncoderPreset Preset { get; set; }

		public int Bitrate { get; set; }

		public bool UseConstantQuality { get; set; }

		public int Quality { get; set; }

		public PixelFormat PixelFormat { get; set; }

		public EncoderSettings()
		{
			Preset = EncoderPreset.Fast;
			Bitrate = 5_000_000;
			UseConstantQuality = false;
			Quality = 23;
			PixelFormat = PixelFormat.RGBA32;
		}

		public static EncoderSettings CreateDefault()
		{
			return new EncoderSettings();
		}

		public static EncoderSettings CreateHighQuality()
		{
			return new EncoderSettings
			{
				Preset = EncoderPreset.Slow,
				Bitrate = 8_000_000,
				UseConstantQuality = false,
				PixelFormat = PixelFormat.RGBA32,
			};
		}

		public static EncoderSettings CreatePerformance()
		{
			return new EncoderSettings
			{
				Preset = EncoderPreset.UltraFast,
				Bitrate = 2_500_000,
				UseConstantQuality = false,
				PixelFormat = PixelFormat.RGBA32,
			};
		}
	}
}
