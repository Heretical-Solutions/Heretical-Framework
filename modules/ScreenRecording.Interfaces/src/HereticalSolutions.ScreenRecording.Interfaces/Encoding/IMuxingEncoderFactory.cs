namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Creates a muxing encoder bound to a specific output file. The recorder
	/// composes with an implementation of this contract instead of a concrete
	/// encoder backend, so the encoder technology (native codec library,
	/// uncompressed writer, or any other container writer) stays a composition
	/// decision outside the recorder.
	///
	/// A factory instance is expected to be reusable: <see cref="Create"/> may be
	/// called once per recording session, and implementations must not share
	/// mutable state between the encoders they return.
	/// </summary>
	public interface IMuxingEncoderFactory
	{
		/// <summary>
		/// Creates a new, uninitialized <see cref="IMuxingEncoder"/> that will write
		/// its container to <paramref name="outputFilePath"/>. The returned encoder
		/// still requires <see cref="IVideoEncoder.InitializeAsync"/> before any
		/// Encode call.
		/// </summary>
		IMuxingEncoder Create(string outputFilePath);
	}
}
