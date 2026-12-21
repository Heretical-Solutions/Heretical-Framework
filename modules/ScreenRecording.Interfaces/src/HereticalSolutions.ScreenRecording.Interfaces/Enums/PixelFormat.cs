namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Pixel layout of a captured <see cref="IVideoFrame"/>. Maps to the native
	/// encoder's input pixel formats.
	/// </summary>
	public enum PixelFormat
	{
		/// <summary>24-bit RGB, 3 bytes per pixel.</summary>
		RGB24,

		/// <summary>32-bit RGBA, 4 bytes per pixel.</summary>
		RGBA32,

		/// <summary>24-bit BGR, 3 bytes per pixel.</summary>
		BGR24,

		/// <summary>32-bit BGRA, 4 bytes per pixel.</summary>
		BGRA32,
	}
}
