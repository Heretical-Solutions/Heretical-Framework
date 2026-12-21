namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// The concrete, self-contained configuration an <see cref="IVideoEncoder"/>
	/// needs to initialize. Built by the recorder from
	/// <see cref="IVideoSettings"/> + <see cref="IEncoderSettings"/> (and audio
	/// settings when muxing), so the encoder does not depend on the higher-level
	/// settings interfaces.
	/// </summary>
	public readonly struct EncoderConfig
	{
		public EncoderConfig(
			int width,
			int height,
			int frameRate,
			VideoCodec codec,
			PixelFormat pixelFormat,
			int bitrate,
			bool useConstantQuality,
			int quality)
		{
			Width = width;
			Height = height;
			FrameRate = frameRate;
			Codec = codec;
			PixelFormat = pixelFormat;
			Bitrate = bitrate;
			UseConstantQuality = useConstantQuality;
			Quality = quality;
		}

		public int Width { get; }

		public int Height { get; }

		public int FrameRate { get; }

		public VideoCodec Codec { get; }

		public PixelFormat PixelFormat { get; }

		public int Bitrate { get; }

		public bool UseConstantQuality { get; }

		public int Quality { get; }

		/// <inheritdoc/>
		public override string ToString()
		{
			return $"{Codec} {Width}x{Height}@{FrameRate} {(UseConstantQuality ? $"q{Quality}" : $"{Bitrate}bps")}";
		}
	}
}
