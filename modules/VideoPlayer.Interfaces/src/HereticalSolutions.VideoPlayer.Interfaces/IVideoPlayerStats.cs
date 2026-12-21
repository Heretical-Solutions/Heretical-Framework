using System;

namespace HereticalSolutions.VideoPlayer
{
	/// <summary>Live telemetry for the current/last session.</summary>
	public interface IVideoPlayerStats
	{
		/// <summary>Frames presented since the last load.</summary>
		long FramesPresented { get; }

		/// <summary>Backend-reported late/dropped frames since the last load.</summary>
		long FramesDropped { get; }

		/// <summary>Accumulated time in the Playing state.</summary>
		TimeSpan PlayTime { get; }

		/// <summary>Measured presentation rate over a sliding 1 s window.</summary>
		float MeasuredFrameRate { get; }

		/// <summary>Current frame ring occupancy in bytes.</summary>
		long BufferBytes { get; }
	}
}
