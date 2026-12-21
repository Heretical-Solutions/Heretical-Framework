using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.Null
{
	/// <summary>
	/// Null external voice source — queued PCM with honest playback simulation.
	/// Pushed frames extend the voice's effective duration; plays continuously
	/// while data is available.
	/// </summary>
	public class NullExternalVoiceSource : IExternalVoiceSource
	{
		private readonly NullDriver driver;
		private readonly Queue<float> pcmQueue = new Queue<float>();
		private BufferFormat format;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public IBuffer Buffer => null; // streaming source — no static buffer

		/// <inheritdoc/>
		public float DefaultVolume { get; set; } = 1f;

		/// <inheritdoc/>
		public float DefaultPitch { get; set; } = 1f;

		/// <inheritdoc/>
		public PlaybackMode DefaultPlaybackMode { get; set; } = PlaybackMode.OneShot;

		/// <inheritdoc/>
		public SpatialSettings Spatial { get; set; } = new SpatialSettings { Is2D = true };

		/// <inheritdoc/>
		public string[] Tags { get; set; } = Array.Empty<string>();

		/// <inheritdoc/>
		public bool IsStreaming => true;

		/// <summary>Frames queued but not yet consumed.</summary>
		public int QueuedFrames
		{
			get { lock (pcmQueue) return pcmQueue.Count / Math.Max(1, format.Channels); }
		}

		/// <summary>Creates the external voice source.</summary>
		public NullExternalVoiceSource(NullDriver driver, string name)
		{
			this.driver = driver;
			Name = name;
			format = new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 32, DataSize = 0 };
		}

		/// <inheritdoc/>
		public void PushPcm(float[] samples, int frameCount, BufferFormat format)
		{
			if (samples == null) throw new ArgumentNullException(nameof(samples));
			this.format = format;

			lock (pcmQueue)
			{
				int count = Math.Min(frameCount * format.Channels, samples.Length);
				for (int i = 0; i < count; i++)
					pcmQueue.Enqueue(samples[i]);
			}
		}

		/// <inheritdoc/>
		public void Flush()
		{
			lock (pcmQueue) pcmQueue.Clear();
		}

		/// <summary>Drains up to maxSamples from the queue (called by the driver during Update).</summary>
		internal int Drain(float[] destination, int maxSamples)
		{
			lock (pcmQueue)
			{
				int count = Math.Min(maxSamples, pcmQueue.Count);
				for (int i = 0; i < count; i++)
					destination[i] = pcmQueue.Dequeue();
				return count;
			}
		}

		/// <inheritdoc/>
		public IVoice Play(VoicePlaybackSettings? overrides = null) =>
			driver.Play(this, overrides);

		/// <inheritdoc/>
		public IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null) =>
			driver.PlayAt(this, position, overrides);

		/// <inheritdoc/>
		public void Dispose() => Flush();
	}
}
