namespace HereticalSolutions.ScreenRecording.Audio
{
	/// <summary>
	/// Marker for the <c>Heretical.ScreenRecording.Audio.Unity</c> assembly.
	/// AudioRenderer (final-mix) IAudioSource is built in Stage 4b (if audio is in
	/// v2.0 scope); Microphone and OS loopback sources are later, additive.
	/// </summary>
	public static class ScreenRecordingAudioMarker
	{
		public const string ModuleName = "ScreenRecording.Audio.Unity";

		public const string Stage = "Stage 0 — skeleton (audio sources land in Stage 4b)";
	}
}
