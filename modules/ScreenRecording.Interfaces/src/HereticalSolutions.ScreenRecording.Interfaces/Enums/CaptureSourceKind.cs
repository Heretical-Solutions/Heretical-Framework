namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// The kind of visual source an <see cref="ICaptureSource"/> captures.
	/// Reported by <see cref="IRecordingCapabilities.Sources"/>.
	/// </summary>
	public enum CaptureSourceKind
	{
		/// <summary>The Unity Game view (what the player sees).</summary>
		GameView,

		/// <summary>A specific Camera's output.</summary>
		Camera,

		/// <summary>A caller-supplied RenderTexture.</summary>
		RenderTexture,

		/// <summary>A rectangular sub-region of a source.</summary>
		Region,

		/// <summary>The OS screen/desktop (platform-native capture). Later.</summary>
		Screen,
	}
}
