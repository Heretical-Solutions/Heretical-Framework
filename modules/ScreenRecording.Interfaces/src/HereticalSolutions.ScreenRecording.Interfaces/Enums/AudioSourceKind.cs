namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// The kind of audio an <see cref="IAudioSource"/> captures. Distinct from the
	/// capture *device*; this selects the logical source.
	/// </summary>
	public enum AudioSourceKind
	{
		/// <summary>No audio (audio lane disabled).</summary>
		None,

		/// <summary>The application's final audio mix (Unity AudioRenderer). Cross-platform, no native code. The default.</summary>
		GameAudio,

		/// <summary>System microphone (Unity Microphone API). Later.</summary>
		Microphone,

		/// <summary>OS-level output loopback (WASAPI / PipeWire monitor). Later, platform-specific.</summary>
		SystemLoopback,
	}
}
