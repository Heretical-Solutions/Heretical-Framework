namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Video capture + encode settings for a recording. Passed to the capture
	/// source and combined with <see cref="IEncoderSettings"/> to build the
	/// encoder's <see cref="EncoderConfig"/>.
	/// </summary>
	public interface IVideoSettings
	{
		/// <summary>The video codec to encode with.</summary>
		VideoCodec Codec { get; set; }

		/// <summary>Target frame rate (frames per second).</summary>
		int FrameRate { get; set; }

		/// <summary>Output resolution.</summary>
		Resolution Resolution { get; set; }

		/// <summary>Which display/monitor to capture (0 = primary).</summary>
		int DisplayIndex { get; set; }

		/// <summary>Whether to include the mouse cursor.</summary>
		bool CaptureCursor { get; set; }

		/// <summary>
		/// The region to capture. Use <see cref="CaptureRegion.FullScreen"/> for the
		/// whole source (the only "full screen" convention).
		/// </summary>
		CaptureRegion CaptureRegion { get; set; }
	}
}
