using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Procedural source — renders oscillators/noise/envelope into a PCM buffer
	/// on the active driver at creation time.
	/// </summary>
	public class ProceduralSource : IProceduralSource
	{
		private const int SAMPLE_RATE = 44100;

		private readonly IAudioDriver driver;
		private readonly float durationSeconds;
		private readonly List<Oscillator> oscillators = new List<Oscillator>();
		private readonly List<NoiseGen> noises = new List<NoiseGen>();
		private readonly List<Envelope> envelopes = new List<Envelope>();

		private IBuffer rendered;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public IBuffer Buffer => rendered;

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

		/// <summary>Creates the procedural source. Renders when generators are present.</summary>
		public ProceduralSource(IAudioDriver driver, string name, float durationSeconds)
		{
			this.driver = driver ?? throw new ArgumentNullException(nameof(driver));
			Name = name;
			this.durationSeconds = Math.Max(0.01f, durationSeconds);
		}

		/// <inheritdoc/>
		public IOscillator AddOscillator(OscillatorType type, float frequency)
		{
			var osc = new Oscillator { Type = type, Frequency = frequency, Amplitude = 0.5f };
			oscillators.Add(osc);
			Invalidate();
			return osc;
		}

		/// <inheritdoc/>
		public INoiseGenerator AddNoiseGenerator(NoiseColor color)
		{
			var noise = new NoiseGen { Color = color, Amplitude = 0.25f };
			noises.Add(noise);
			Invalidate();
			return noise;
		}

		/// <inheritdoc/>
		public IEnvelopeGenerator AddEnvelope(float attack, float decay, float sustain, float release)
		{
			var env = new Envelope { Attack = attack, Decay = decay, Sustain = sustain, Release = release };
			envelopes.Add(env);
			Invalidate();
			return env;
		}

		/// <inheritdoc/>
		public void Clear()
		{
			oscillators.Clear();
			noises.Clear();
			envelopes.Clear();
			Invalidate();
		}

		private void Invalidate()
		{
			if (rendered != null)
			{
				driver.DestroyBuffer(rendered);
				rendered = null;
			}
		}

		/// <summary>Renders the PCM mix and uploads it to the driver.</summary>
		private void EnsureRendered()
		{
			if (rendered != null) return;

			int frames = (int)(durationSeconds * SAMPLE_RATE);
			var pcm = new float[frames];
			var random = new Random(12345);

			float pinkL0 = 0f, pinkL1 = 0f, pinkL2 = 0f; // pink filter state (Paul Kellet approx, per-sample)
			float brownLast = 0f;

			for (int i = 0; i < frames; i++)
			{
				float t = i / (float)SAMPLE_RATE;
				float sample = 0f;

				foreach (var osc in oscillators)
					sample += osc.Amplitude * Waveform(osc.Type, osc.Frequency * t);

				foreach (var noise in noises)
				{
					float white = (float)(random.NextDouble() * 2.0 - 1.0);
					float value;
					switch (noise.Color)
					{
						case NoiseColor.Pink:
							pinkL0 = 0.99765f * pinkL0 + white * 0.0990460f;
							pinkL1 = 0.96300f * pinkL1 + white * 0.2965164f;
							pinkL2 = 0.57000f * pinkL2 + white * 1.0526913f;
							value = (pinkL0 + pinkL1 + pinkL2 + white * 0.1848f) * 0.25f;
							break;
						case NoiseColor.Brown:
							brownLast = (brownLast + 0.02f * white) / 1.02f;
							value = brownLast * 3.5f;
							break;
						default:
							value = white;
							break;
					}
					sample += noise.Amplitude * value;
				}

				// ADSR envelope(s): multiply through (first envelope wins; multi-envelope is
				// averaged for simplicity).
				if (envelopes.Count > 0)
				{
					float envSum = 0f;
					foreach (var env in envelopes)
						envSum += env.Evaluate(t, durationSeconds);
					sample *= envSum / envelopes.Count;
				}

				pcm[i] = Math.Clamp(sample, -1f, 1f);
			}

			var bytes = new byte[pcm.Length * 2];
			for (int i = 0; i < pcm.Length; i++)
			{
				short s = (short)(pcm[i] * 32767f);
				bytes[i * 2] = (byte)(s & 0xFF);
				bytes[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
			}

			rendered = driver.CreateBuffer(
				bytes,
				new BufferFormat { SampleRate = SAMPLE_RATE, Channels = 1, BitDepth = 16, DataSize = bytes.Length },
				Name);
		}

		private static float Waveform(OscillatorType type, float phase)
		{
			float p = phase - (float)Math.Floor(phase); // 0..1
			switch (type)
			{
				case OscillatorType.Sine:
					return (float)Math.Sin(2.0 * Math.PI * phase);
				case OscillatorType.Square:
					return p < 0.5f ? 1f : -1f;
				case OscillatorType.Sawtooth:
					return 2f * p - 1f;
				case OscillatorType.Triangle:
					return p < 0.5f ? 4f * p - 1f : 3f - 4f * p;
				default:
					return 0f;
			}
		}

		/// <inheritdoc/>
		public IVoice Play(VoicePlaybackSettings? overrides = null)
		{
			EnsureRendered();
			return driver.Play(this, overrides);
		}

		/// <inheritdoc/>
		public IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null)
		{
			EnsureRendered();
			return driver.PlayAt(this, position, overrides);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			Invalidate();
		}

		// ── generator implementations ──

		private class Oscillator : IOscillator
		{
			public OscillatorType Type { get; set; }
			public float Frequency { get; set; }
			public float Amplitude { get; set; }
		}

		private class NoiseGen : INoiseGenerator
		{
			public NoiseColor Color { get; set; }
			public float Amplitude { get; set; }
		}

		private class Envelope : IEnvelopeGenerator
		{
			public float Attack { get; set; }
			public float Decay { get; set; }
			public float Sustain { get; set; }
			public float Release { get; set; }

			public float Evaluate(float t, float totalDuration)
			{
				float releaseStart = Math.Max(0f, totalDuration - Release);

				if (t < Attack)
					return Attack > 0f ? t / Attack : 1f;

				if (t < Attack + Decay)
				{
					float decayT = (t - Attack) / Math.Max(Decay, 1e-6f);
					return 1f - (1f - Sustain) * decayT;
				}

				if (t < releaseStart)
					return Sustain;

				float releaseT = (t - releaseStart) / Math.Max(Release, 1e-6f);
				return Sustain * (1f - Math.Clamp(releaseT, 0f, 1f));
			}
		}
	}
}
