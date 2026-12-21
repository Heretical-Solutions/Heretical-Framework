using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Audio.Drivers.Null
{
	/// <summary>
	/// Test audio driver (null implementation). No audio device required.
	/// Honest state simulation: voices track Playing/Paused/Stopped and advance
	/// ElapsedTime on Update; one-shot voices stop themselves at end of buffer.
	/// </summary>
	public class NullDriver : IAudioDriver, ISpatialAudioDriver, IExternalVoiceSourceDriver
	{
		private bool initialized = false;
		private readonly ILogger logger;
		private float globalVolume = 1.0f;

		private readonly List<NullVoice> activeVoices = new List<NullVoice>();

		/// <inheritdoc/>
		public AudioDriverInfo Info { get; } = new AudioDriverInfo
		{
			Name = "Null",
			Description = "Test driver (no audio device). Simulates state and timing.",
			SupportedPlatforms = new[] { "Any" },
			IsBundled = false
		};

		/// <inheritdoc/>
		public AudioDriverCapabilities Capabilities =>
			AudioDriverCapabilities.Playback |
			AudioDriverCapabilities.Spatial |
			AudioDriverCapabilities.ExternalVoice;

		/// <inheritdoc/>
		public bool IsInitialized => initialized;

		/// <summary>
		/// Parameterless ctor used by DriverCatalog discovery.
		/// </summary>
		public NullDriver()
		{
			logger = null;
		}

		/// <summary>
		/// Ctor with an optional framework logger.
		/// </summary>
		public NullDriver(ILogger logger)
		{
			this.logger = logger;
		}

		/// <inheritdoc/>
		public bool Initialize(AudioSettings settings)
		{
			logger?.Log("NullDriver initialized");
			initialized = true;
			return true;
		}

		/// <inheritdoc/>
		public void Shutdown()
		{
			initialized = false;
			lock (activeVoices)
				activeVoices.Clear();
		}

		/// <inheritdoc/>
		public TCapability GetCapability<TCapability>() where TCapability : class
		{
			if (typeof(TCapability).IsAssignableFrom(GetType()))
				return this as TCapability;
			return null;
		}

		/// <inheritdoc/>
		public IReadOnlyList<AudioDeviceInfo> EnumerateDevices()
		{
			return new List<AudioDeviceInfo>
			{
				new AudioDeviceInfo
				{
					Id = "null-device",
					Name = "Null Driver Device",
					IsDefault = true
				}
			};
		}

		/// <inheritdoc/>
		public IBuffer CreateBuffer(byte[] audioData, BufferFormat format, string name = null)
		{
			return new NullBuffer(audioData, format, name ?? "NullBuffer", this);
		}

		/// <inheritdoc/>
		public IBuffer CreateBufferFromFile(string filePath, string name = null)
		{
			// Test stub: a 1-second, mono, 44.1kHz silence buffer.
			var format = new BufferFormat
			{
				SampleRate = 44100,
				Channels = 1,
				BitDepth = 16,
				DataSize = 44100 * 2
			};
			return new NullBuffer(new byte[format.DataSize], format, name ?? filePath, this);
		}

		/// <inheritdoc/>
		public IBuffer CreateStreamingBuffer(string filePath, string name = null)
		{
			return new NullStreamingBuffer(new byte[0], name ?? filePath, this);
		}

		/// <inheritdoc/>
		public void DestroyBuffer(IBuffer buffer)
		{
			(buffer as IDisposable)?.Dispose();
		}

		/// <inheritdoc/>
		public ISource CreateSource(IBuffer buffer, string name = null)
		{
			if (!(buffer is NullBuffer) && !(buffer is NullStreamingBuffer))
				throw new ArgumentException("Buffer belongs to another driver", nameof(buffer));
			return new NullSource(this, buffer, name);
		}

		/// <summary>
		/// Creates an external (pushed PCM) voice source — e.g., voice chat.
		/// </summary>
		public IExternalVoiceSource CreateExternalVoiceSource(string name)
		{
			return new NullExternalVoiceSource(this, name);
		}

		/// <inheritdoc/>
		public IVoice Play(ISource source, VoicePlaybackSettings? overrides = null)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));

			var voice = new NullVoice(source)
			{
				Volume = overrides?.Volume ?? source.DefaultVolume,
				Pitch = overrides?.Pitch ?? source.DefaultPitch
			};

			Track(voice);
			return voice;
		}

		/// <inheritdoc/>
		public IVoice PlayAt(ISource source, Vector3 position, VoicePlaybackSettings? overrides = null)
		{
			var voice = (NullVoice)Play(source, overrides);
			voice.Position = position;
			return voice;
		}

		internal void Track(NullVoice voice)
		{
			lock (activeVoices)
				activeVoices.Add(voice);
		}

		/// <inheritdoc/>
		public IListener CreateListener()
		{
			return new NullListener();
		}

		/// <inheritdoc/>
		public IListener CreateListener(Vector3 position, Vector3 forward, Vector3 up)
		{
			var listener = new NullListener
			{
				Position = position,
				Forward = forward,
				Up = up
			};
			return listener;
		}

		/// <inheritdoc/>
		public float GlobalVolume
		{
			get => globalVolume;
			set => globalVolume = Math.Clamp(value, 0.0f, 1.0f);
		}

		/// <inheritdoc/>
		public int ActiveVoiceCount
		{
			get
			{
				lock (activeVoices)
				{
					int count = 0;
					foreach (var v in activeVoices)
						if (v.State == VoiceState.Playing)
							count++;
					return count;
				}
			}
		}

		/// <inheritdoc/>
		public int MaxVoiceCount => 128;

		/// <summary>
		/// Advances simulated playback: ElapsedTime accumulates, one-shot voices
		/// stop at TotalDuration, looped voices wrap.
		/// </summary>
		public void Update(float deltaTime)
		{
			lock (activeVoices)
			{
				for (int i = activeVoices.Count - 1; i >= 0; i--)
				{
					var voice = activeVoices[i];
					voice.SimulateUpdate(deltaTime);
					if (voice.IsStopped && voice.AutoRemove)
						activeVoices.RemoveAt(i);
				}
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			Shutdown();
		}

		// ──────────── ISpatialAudioDriver ────────────

		private float speedOfSound = 343f;

		/// <inheritdoc/>
		public float SpeedOfSound { get => speedOfSound; set => speedOfSound = value; }

		/// <inheritdoc/>
		public void Set3DSourcePosition(IVoice voice, Vector3 position)
		{
			if (voice is NullVoice v) v.Position = position;
		}

		/// <inheritdoc/>
		public void Set3DSourceVelocity(IVoice voice, Vector3 velocity)
		{
			if (voice is NullVoice v) v.Velocity = velocity;
		}

		/// <inheritdoc/>
		public void Set3DListenerPose(IListener listener) { /* Null listener already stores pose */ }

		/// <inheritdoc/>
		public void Set3DSourceAttenuation(IVoice voice, DistanceModel model, float rolloffFactor) { /* simulated: no attenuation */ }

		/// <inheritdoc/>
		public void Set3DSourceMinMaxDistance(IVoice voice, float minDistance, float maxDistance) { /* no-op on null */ }

		/// <inheritdoc/>
		public void Set3DSourceDoppler(IVoice voice, float dopplerFactor) { /* no-op on null */ }
	}

	internal class NullBuffer : IBuffer
	{
		public Guid Id { get; } = Guid.NewGuid();
		public string Name { get; }
		public IAudioDriver Owner { get; }
		public BufferFormat Format { get; }
		public BufferState State => BufferState.Ready;
		public TimeSpan Duration { get; }
		public int DataSize { get; }
		public bool IsStreaming => false;
		public IReadOnlyList<float> Samples => Array.Empty<float>();

		public NullBuffer(byte[] data, BufferFormat format, string name, IAudioDriver owner)
		{
			Name = name;
			Format = format;
			Owner = owner;
			DataSize = data?.Length ?? 0;

			int bytesPerSample = Math.Max(1, format.BitDepth / 8);
			int channels = Math.Max(1, format.Channels);
			int bytesPerFrame = bytesPerSample * channels;
			Duration = format.SampleRate > 0 && bytesPerFrame > 0
				? TimeSpan.FromSeconds(DataSize / (double)(format.SampleRate * bytesPerFrame))
				: TimeSpan.Zero;
		}

		public void Dispose() { }
	}

	internal class NullStreamingBuffer : IStreamingBuffer
	{
		public Guid Id { get; } = Guid.NewGuid();
		public string Name { get; }
		public IAudioDriver Owner { get; }
		public BufferFormat Format => new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16 };
		public BufferState State => BufferState.Ready;
		public TimeSpan Duration => TimeSpan.Zero;
		public int DataSize => 0;
		public bool IsStreaming => true;
		public IReadOnlyList<float> Samples => Array.Empty<float>();
		public int ChunkSize => 4096;
		public float BufferedPercentage => 1f;
		public int Underruns => 0;

		public NullStreamingBuffer(byte[] data, string name, IAudioDriver owner)
		{
			Name = name;
			Owner = owner;
		}

		public void Dispose() { }
	}
}
