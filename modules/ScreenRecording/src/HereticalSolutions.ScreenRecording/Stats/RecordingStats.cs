using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Mutable implementation of <see cref="IRecordingStats"/>; the recorder and
	/// its pipeline update these counters live. Counters are not reset between
	/// reads — they describe the current/last session.
	/// </summary>
	public sealed class RecordingStats
		: IRecordingStats
	{
		private readonly object gate = new object();

		private long capturedFrames;
		private long encodedFrames;
		private long droppedFrames;
		private long duplicatedFrames;
		private long capturedAudioBuffers;
		private long encodedAudioBuffers;
		private long encodedBytes;
		private int queuedFrames;
		private double effectiveCaptureFps;

		public long CapturedFrames { get { lock (gate) { return capturedFrames; } } }

		public long EncodedFrames { get { lock (gate) { return encodedFrames; } } }

		public long DroppedFrames { get { lock (gate) { return droppedFrames; } } }

		public long DuplicatedFrames { get { lock (gate) { return duplicatedFrames; } } }

		public double EffectiveCaptureFps { get { lock (gate) { return effectiveCaptureFps; } } }

		public long CapturedAudioBuffers { get { lock (gate) { return capturedAudioBuffers; } } }

		public long EncodedAudioBuffers { get { lock (gate) { return encodedAudioBuffers; } } }

		public int QueuedFrames { get { lock (gate) { return queuedFrames; } } }

		public long EncodedBytes { get { lock (gate) { return encodedBytes; } } }

		public void IncrementCapturedFrames() { lock (gate) { capturedFrames++; } }

		public void IncrementEncodedFrames() { lock (gate) { encodedFrames++; } }

		public void IncrementDroppedFrames() { lock (gate) { droppedFrames++; } }

		public void IncrementDuplicatedFrames() { lock (gate) { duplicatedFrames++; } }

		public void IncrementCapturedAudioBuffers() { lock (gate) { capturedAudioBuffers++; } }

		public void IncrementEncodedAudioBuffers() { lock (gate) { encodedAudioBuffers++; } }

		public void AddEncodedBytes(long bytes) { lock (gate) { encodedBytes += bytes; } }

		public void SetQueuedFrames(int count) { lock (gate) { queuedFrames = count; } }

		public void SetEffectiveCaptureFps(double fps) { lock (gate) { effectiveCaptureFps = fps; } }

		/// <summary>Resets all counters (called at the start of a new session).</summary>
		public void Reset()
		{
			lock (gate)
			{
				capturedFrames = 0;
				encodedFrames = 0;
				droppedFrames = 0;
				duplicatedFrames = 0;
				capturedAudioBuffers = 0;
				encodedAudioBuffers = 0;
				encodedBytes = 0;
				queuedFrames = 0;
				effectiveCaptureFps = 0.0;
			}
		}
	}
}
