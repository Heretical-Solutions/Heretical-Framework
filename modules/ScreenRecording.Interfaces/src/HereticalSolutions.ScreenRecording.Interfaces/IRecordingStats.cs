namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Live, queryable telemetry for a recording session — a first-class part of
	/// the API, not just log lines. Counters make quality loss and pacing behavior
	/// observable (e.g. frame duplication / drops under load) instead of silent.
	/// </summary>
	public interface IRecordingStats
	{
		/// <summary>Frames produced by the capture source.</summary>
		long CapturedFrames { get; }

		/// <summary>Frames actually handed to the encoder.</summary>
		long EncodedFrames { get; }

		/// <summary>Frames dropped by the bounded queue's overflow policy.</summary>
		long DroppedFrames { get; }

		/// <summary>
		/// Frames duplicated by constant-frame-rate pacing to hold duration when
		/// capture could not keep up.
		/// </summary>
		long DuplicatedFrames { get; }

		/// <summary>Current effective capture rate (frames/second).</summary>
		double EffectiveCaptureFps { get; }

		/// <summary>Audio buffers captured (0 when recording video-only).</summary>
		long CapturedAudioBuffers { get; }

		/// <summary>Audio buffers encoded (0 when recording video-only).</summary>
		long EncodedAudioBuffers { get; }

		/// <summary>Current depth of the video frame queue.</summary>
		int QueuedFrames { get; }

		/// <summary>Running total of bytes written by the encoder (real, not estimated).</summary>
		long EncodedBytes { get; }
	}
}
