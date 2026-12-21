using System.Collections.Generic;

namespace HereticalSolutions.Audio
{
	/// <summary>
	/// Streaming buffer interface. Backed by a chunked source rather than a fully-resident PCM array.
	/// </summary>
	public interface IStreamingBuffer : IBuffer
	{
		/// <summary>Buffer size used for streaming.</summary>
		int ChunkSize { get; }

		/// <summary>Current buffered percentage (0..1).</summary>
		float BufferedPercentage { get; }

		/// <summary>Buffer underruns in current stream.</summary>
		int Underruns { get; }
	}

	/// <summary>
	/// Streaming statistics.
	/// </summary>
	public struct StreamingStats
	{
		/// <summary>Currently active streams.</summary>
		public int ActiveStreams;

		/// <summary>Total streams created.</summary>
		public int TotalStreams;

		/// <summary>Total bytes read from disk / decoded.</summary>
		public long BytesRead;

		/// <summary>Current approximate throughput.</summary>
		public long BytesPerSecond;
	}

	/// <summary>
	/// Settings for streaming buffer creation.
	/// </summary>
	public struct StreamingSettings
	{
		/// <summary>Chunk size for streaming (in bytes).</summary>
		public int ChunkSize;

		/// <summary>Whether the stream is looping.</summary>
		public bool IsLooping;

		/// <summary>Start offset (in seconds).</summary>
		public float StartTime;

		/// <summary>End time (in seconds).</summary>
		public float EndTime;
	}
}
