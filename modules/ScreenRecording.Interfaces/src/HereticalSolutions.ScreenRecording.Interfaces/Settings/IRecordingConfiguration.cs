namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// The full configuration for a recording session.
	/// </summary>
	public interface IRecordingConfiguration
	{
		/// <summary>Output file path (including filename and extension).</summary>
		string OutputFilePath { get; }

		/// <summary>
		/// What to capture: <see cref="RecordingMode.VideoOnly"/> (default) or
		/// <see cref="RecordingMode.VideoAudio"/>. Validated against
		/// <see cref="IRecordingCapabilities.Modes"/>.
		/// </summary>
		RecordingMode Mode { get; }

		/// <summary>Video capture/encode settings.</summary>
		IVideoSettings Video { get; }

		/// <summary>Audio settings (only used when <see cref="Mode"/> is VideoAudio).</summary>
		IAudioSettings Audio { get; }

		/// <summary>Encoder quality/speed settings.</summary>
		IEncoderSettings Encoder { get; }
	}
}
