using System;

namespace HereticalSolutions.ScreenRecording.Encoder.Raw
{
	/// <summary>
	/// Creates <see cref="RawMuxingEncoder"/> instances that write an uncompressed
	/// RIFF/AVI container. Each call returns a new encoder, so a single factory
	/// instance can drive repeated recording sessions.
	/// </summary>
	public sealed class RawMuxingEncoderFactory
		: IMuxingEncoderFactory
	{
		/// <inheritdoc/>
		public IMuxingEncoder Create(string outputFilePath)
		{
			if (string.IsNullOrWhiteSpace(outputFilePath))
			{
				throw new ArgumentException("Output file path is required.", nameof(outputFilePath));
			}

			return new RawMuxingEncoder(outputFilePath);
		}
	}
}
