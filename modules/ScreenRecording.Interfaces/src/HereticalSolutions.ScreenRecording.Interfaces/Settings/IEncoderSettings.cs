namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Encoder quality/speed settings.
	/// </summary>
	public interface IEncoderSettings
	{
		/// <summary>Speed-vs-quality preset.</summary>
		EncoderPreset Preset { get; set; }

		/// <summary>
		/// Target bitrate in bits per second. When <see cref="UseConstantQuality"/>
		/// is false this is the primary rate control.
		/// </summary>
		int Bitrate { get; set; }

		/// <summary>
		/// When true, encode in constant-quality (CRF-like) mode using
		/// <see cref="Quality"/> instead of a hard bitrate, where the encoder
		/// supports it.
		/// </summary>
		bool UseConstantQuality { get; set; }

		/// <summary>
		/// Constant-quality factor (encoder-specific range; lower = higher quality).
		/// Only used when <see cref="UseConstantQuality"/> is true.
		/// </summary>
		int Quality { get; set; }

		/// <summary>The pixel format fed to the encoder (must match capture output).</summary>
		PixelFormat PixelFormat { get; set; }
	}
}
