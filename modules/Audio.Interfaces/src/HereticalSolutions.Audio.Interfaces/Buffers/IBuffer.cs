using System;
using System.Collections.Generic;

namespace HereticalSolutions.Audio
{
	/// <summary>
	/// Core buffer interface. Handles PCM data.
	/// </summary>
	public interface IBuffer : IDisposable
	{
		/// <summary>Unique identifier for this buffer.</summary>
		Guid Id { get; }

		/// <summary>Name of the buffer.</summary>
		string Name { get; }

		/// <summary>The driver that owns this buffer.</summary>
		IAudioDriver Owner { get; }

		/// <summary>PCM format of the buffer.</summary>
		BufferFormat Format { get; }

		/// <summary>State of buffer loading (Loading / Ready / Failed).</summary>
		BufferState State { get; }

		/// <summary>Duration of the buffer.</summary>
		TimeSpan Duration { get; }

		/// <summary>Data size of the buffer.</summary>
		int DataSize { get; }

		/// <summary>True if this is a streaming buffer.</summary>
		bool IsStreaming { get; }

		/// <summary>Raw PCM samples (may be null for streamed buffers).</summary>
		IReadOnlyList<float> Samples { get; }
	}
}
