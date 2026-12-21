using System;
using System.Collections.Generic;
using System.IO;

namespace HereticalSolutions.Audio.Core
{
	/// <summary>
	/// Decodes audio files to PCM buffers.
	/// </summary>
	public interface IDecoder
	{
		/// <summary>
		/// Whether this decoder can decode the given file.
		/// </summary>
		bool CanDecode(string filePath);

		/// <summary>
		/// Decodes the file into a buffer content.
		/// </summary>
		IBufferContent Decode(string filePath);
	}

	/// <summary>
	/// A decoded buffer content.
	/// </summary>
	public interface IBufferContent
	{
		/// <summary>Decoded PCM samples.</summary>
		float[] Samples { get; }

		/// <summary>PCM format.</summary>
		BufferFormat Format { get; }

		/// <summary>Duration of the decoded audio.</summary>
		TimeSpan Duration { get; }
	}
}