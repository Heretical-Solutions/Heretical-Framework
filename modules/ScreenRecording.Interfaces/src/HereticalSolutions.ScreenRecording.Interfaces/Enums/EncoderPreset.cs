namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Encoder speed-vs-quality preset, mapped to the underlying encoder's
	/// preset control by the encoder implementation. For debugging-first
	/// recording the fast end is typical.
	/// </summary>
	public enum EncoderPreset
	{
		/// <summary>Slowest, best quality.</summary>
		VerySlow,

		/// <summary>Slower, better quality.</summary>
		Slower,

		/// <summary>Slow, good quality.</summary>
		Slow,

		/// <summary>Balanced.</summary>
		Medium,

		/// <summary>Fast, decent quality.</summary>
		Fast,

		/// <summary>Faster, lower quality.</summary>
		Faster,

		/// <summary>Very fast, lowest quality.</summary>
		VeryFast,

		/// <summary>Ultra fast — intended for real-time capture.</summary>
		UltraFast,
	}
}
