namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// What a recording session captures. Chosen in
	/// <see cref="IRecordingConfiguration.Mode"/>; validated against
	/// <see cref="IRecordingCapabilities.Modes"/>.
	/// </summary>
	public enum RecordingMode
	{
		/// <summary>Video only. The audio lane is absent entirely.</summary>
		VideoOnly,

		/// <summary>Video and audio, muxed into one container, timestamped from the same shared clock (A/V in sync).</summary>
		VideoAudio,
	}
}
