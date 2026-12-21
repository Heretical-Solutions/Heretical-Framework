using System;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>
	/// Configuration for a video player instance. Validation rules are enforced
	/// by <see cref="Validate"/>; defaults are sensible for local file playback.
	/// </summary>
	public sealed class VideoPlayerConfiguration
	{
		/// <summary>Prefer hardware decoding when the backend supports it.</summary>
		public bool HardwareDecodingPreferred = true;

		/// <summary>Network input caching in milliseconds (latency vs. smoothness).</summary>
		public int NetworkCachingMs = 1000;

		/// <summary>Decode ring buffer size (2..8).</summary>
		public int MaxFrameBuffers = 3;

		/// <summary>
		/// Escape hatch for streams that never emit an end-of-media event:
		/// enables position-poll loop detection. Off by default.
		/// </summary>
		public bool PollBasedLoopFallback = false;

		/// <summary>End-of-media tolerance for the poll fallback path, in milliseconds.</summary>
		public int LoopEndToleranceMs = 100;

		/// <summary>Re-open network sources that die mid-playback (exponential backoff).</summary>
		public bool ReconnectOnStreamLoss = true;

		/// <summary>Maximum reconnect attempts before transitioning to Failed (0..16).</summary>
		public int ReconnectMaxAttempts = 5;

		/// <summary>
		/// Optional debug log sink. The core has no framework logging dependency;
		/// hosts bridge this to their logger.
		/// </summary>
		public Action<string> LogSink = null;

		/// <summary>Validates the configuration; throws <see cref="ArgumentOutOfRangeException"/> on violation.</summary>
		public void Validate()
		{
			if (NetworkCachingMs < 0)
				throw new ArgumentOutOfRangeException(nameof(NetworkCachingMs), "Must be >= 0");

			if (MaxFrameBuffers < 2 || MaxFrameBuffers > 8)
				throw new ArgumentOutOfRangeException(nameof(MaxFrameBuffers), "Must be in [2, 8]");

			if (LoopEndToleranceMs < 0)
				throw new ArgumentOutOfRangeException(nameof(LoopEndToleranceMs), "Must be >= 0");

			if (ReconnectMaxAttempts < 0 || ReconnectMaxAttempts > 16)
				throw new ArgumentOutOfRangeException(nameof(ReconnectMaxAttempts), "Must be in [0, 16]");
		}

		/// <summary>Returns a validated copy of the default configuration.</summary>
		public static VideoPlayerConfiguration Default()
		{
			var config = new VideoPlayerConfiguration();

			config.Validate();

			return config;
		}
	}
}
