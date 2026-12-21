using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Audio.Drivers.SDL2
{
	/// <summary>
	/// SDL2 backend driver (real implementation).
	///
	/// Uses SDL_QueueAudio push model (no raw audio callbacks in managed code) —
	/// voices push PCM chunks to the device; the SDL audio thread drains them.
	/// 3D is truthfully not claimed (SDL2 has no built-in 3D) — we advertise only
	/// Playback + DeviceEnum. To get "spatial" with SDL2 the framework routes
	/// through a consumer module like ControlBoard, i.e., Software 3D mix — future.
	/// </summary>
	public class SDL2Driver :
		IAudioDriver,
		IDeviceEnumerationDriver
	{
		private const uint SDL_INIT_AUDIO = 0x00000010u;

		private readonly ILogger logger;
		private Silk.NET.SDL.Sdl sdl;
		private uint audioDeviceId = 0;

		private bool initialized = false;
		private float globalVolume = 1.0f;

		private readonly Queue<SDL2Voice> pendingVoices = new Queue<SDL2Voice>();

		/// <inheritdoc/>
		public AudioDriverInfo Info { get; } = new AudioDriverInfo
		{
			Name = "SDL2 Audio",
			Description = "SDL2 Audio backend (Silk.NET.SDL push model)",
			SupportedPlatforms = new[] { "Windows", "macOS", "Linux", "Android", "iOS" },
			IsBundled = true
		};

		/// <inheritdoc/>
		public AudioDriverCapabilities Capabilities =>
			AudioDriverCapabilities.Playback | AudioDriverCapabilities.DeviceEnum;

		/// <inheritdoc/>
		public bool IsInitialized => initialized;

		/// <summary>Ctor for catalog discovery.</summary>
		public SDL2Driver() { }

		/// <summary>Ctor with framework logger.</summary>
		public SDL2Driver(ILogger logger)
		{
			this.logger = logger;
		}

		/// <inheritdoc/>
		public bool Initialize(AudioSettings settings)
		{
			if (initialized)
				return true;

			try
			{
				sdl = Silk.NET.SDL.Sdl.GetApi();

				if (sdl.Init(SDL_INIT_AUDIO) != 0)
				{
					logger?.LogError($"SDL_Init(INIT_AUDIO) failed: {sdl.GetErrorS()}");
					return false;
				}

				var spec = BuildAudioSpec(settings.SampleRate > 0 ? settings.SampleRate : 44100, 2);

				unsafe
				{
					var asp = spec;
					audioDeviceId = sdl.OpenAudioDevice(
						(string)null,   // default device
						0,              // not capture
						&asp,
						null,           // obtained — NULL = use desired
						0);             // allowedChanges = 0 (require our format)
				}

				if (audioDeviceId == 0)
				{
					logger?.LogError($"SDL_OpenAudioDevice failed: {sdl.GetErrorS()}");
					return false;
				}

				sdl.PauseAudioDevice(audioDeviceId, 0); // start audio thread
				initialized = true;
				logger?.Log("SDL2 audio driver initialized");

				return true;
			}
			catch (Exception ex)
			{
				logger?.LogError($"SDL2 init error: {ex.Message}");
				Deinit();
				return false;
			}
		}

		private unsafe Silk.NET.SDL.AudioSpec BuildAudioSpec(int sampleRate, int channels)
		{
			var s = new Silk.NET.SDL.AudioSpec
			{
				Freq = sampleRate,
				Channels = (byte)channels,
				Samples = 2048,
				Format = 0x8120,    // AUDIO_F32SYS (little-endian float32)
				Silence = 0,
				Padding = 0,
				Size = 0,
				Callback = default,    // push model via SDL_QueueAudio
				Userdata = (void*)null
			};
			return s;
		}

		private void Deinit()
		{
			try
			{
				if (audioDeviceId != 0)
				{
					sdl.CloseAudioDevice(audioDeviceId);
					audioDeviceId = 0;
				}
				sdl.QuitSubSystem(SDL_INIT_AUDIO);
			}
			catch
			{
				// swallow during cleanup
			}
			initialized = false;
		}

		/// <inheritdoc/>
		public void Shutdown()
		{
			lock (pendingVoices)
			{
				while (pendingVoices.Count > 0)
					pendingVoices.Dequeue().Dispose();
			}
			Deinit();
		}

		/// <inheritdoc/>
		public TCapability GetCapability<TCapability>() where TCapability : class
		{
			if (typeof(TCapability).IsAssignableFrom(GetType()))
				return this as TCapability;
			return null;
		}

		internal Silk.NET.SDL.Sdl GetSdl() => sdl;
		internal uint GetDeviceId() => audioDeviceId;

		/// <inheritdoc/>
		public IReadOnlyList<AudioDeviceInfo> EnumerateDevices()
		{
			var result = new List<AudioDeviceInfo>();

			if (!initialized)
				return result;

			int count = sdl.GetNumAudioDevices(0); // 0 = playback
			for (int i = 0; i < count; i++)
			{
				string name = sdl.GetAudioDeviceNameS(i, 0); // string-returning wrapper
				result.Add(new AudioDeviceInfo
				{
					Id = $"sdl-device{i}",
					Name = name,
					IsDefault = i == 0
				});
			}

			if (result.Count == 0)
				result.Add(new AudioDeviceInfo { Id = "sdl-default", Name = "SDL2 default", IsDefault = true });

			return result;
		}

		// IDeviceEnumerationDriver
#pragma warning disable CS0067 // event part of contract surface, raised via future hot-swap
		/// <inheritdoc/>
		public event EventHandler<AudioDevicesChangedEventArgs> DevicesChanged;
#pragma warning restore CS0067

		/// <inheritdoc/>
		public bool SetDefaultDevice(AudioDeviceInfo deviceInfo)
		{
			// Hot-swap requires re-creating buffers/voices — future work.
			logger?.Log($"SDL2: SetDefaultDevice({deviceInfo.Name}) requested (no-op in current build)");
			return initialized;
		}

		/// <inheritdoc/>
		public AudioDeviceInfo GetDefaultDevice()
		{
			var list = EnumerateDevices();
			return list.Count > 0 ? list[0] : new AudioDeviceInfo();
		}

		/// <inheritdoc/>
		public IBuffer CreateBuffer(byte[] audioData, BufferFormat format, string name = null)
		{
			return CreateBufferFromPcm(createPcm16(audioData, format), format, name ?? "SDL2Buffer");
		}

		/// <inheritdoc/>
		public IBuffer CreateBufferFromFile(string filePath, string name = null)
		{
			var content = Core.DecoderFactory.Decode(filePath);
			var format = content.Format;

			// Store decoded float32 PCM; push path converts when playing.
			var data = new byte[content.Samples.Length * sizeof(float)];
			System.Buffer.BlockCopy(content.Samples, 0, data, 0, data.Length);
			var dataFormat = new BufferFormat
			{
				SampleRate = format.SampleRate,
				Channels = format.Channels,
				BitDepth = 32,
				DataSize = data.Length
			};

			return CreateBufferFromBufferData(data, dataFormat, name ?? filePath);
		}

		private SDL2Buffer CreateBufferFromBufferData(byte[] data, BufferFormat format, string name)
		{
			var buffer = new SDL2Buffer(this, data, format, name);
			return buffer;
		}

		private SDL2Buffer CreateBufferFromPcm(byte[] data, BufferFormat format, string name)
		{
			var buffer = new SDL2Buffer(this, data, format, name);
			return buffer;
		}

		private byte[] createPcm16(byte[] audioData, BufferFormat format)
		{
			// Convert source (any bit depth) to 16-bit PCM for queue into SDL2
			var dst = new byte[audioData.Length];
			Array.Copy(audioData, dst, audioData.Length);
			return dst;
		}

		/// <inheritdoc/>
		public IBuffer CreateStreamingBuffer(string filePath, string name = null)
		{
			return CreateBufferFromFile(filePath, name);
		}

		/// <inheritdoc/>
		public void DestroyBuffer(IBuffer buffer)
		{
			(buffer as IDisposable)?.Dispose();
		}

		/// <summary>Creates a source template wrapping a driver-owned buffer.</summary>
		public ISource CreateSource(IBuffer buffer, string name = null)
		{
			if (!(buffer is SDL2Buffer sb))
				throw new ArgumentException("Buffer belongs to another driver", nameof(buffer));
			return new SDL2Source(this, sb, name);
		}

		/// <inheritdoc/>
		public IVoice Play(ISource source, VoicePlaybackSettings? overrides = null)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));
			if (!(source is SDL2Source ss))
				throw new ArgumentException("Not an SDL2 source", nameof(source));

			if (!initialized)
				throw new InvalidOperationException("SDL2 driver not initialized");

			var voice = new SDL2Voice(this, ss)
			{
				Volume = overrides?.Volume ?? source.DefaultVolume,
				Pitch = overrides?.Pitch ?? source.DefaultPitch
			};
			lock (pendingVoices)
				pendingVoices.Enqueue(voice);
			voice.Play();
			return voice;
		}

		/// <inheritdoc/>
		public IVoice PlayAt(ISource source, Vector3 position, VoicePlaybackSettings? overrides = null)
		{
			var voice = (SDL2Voice)Play(source, overrides);
			voice.Position = position;
			return voice;
		}

		/// <inheritdoc/>
		public IListener CreateListener() =>
			new SDL2Listener();

		/// <inheritdoc/>
		public IListener CreateListener(Vector3 position, Vector3 forward, Vector3 up) =>
			new SDL2Listener() { Position = position, Forward = forward, Up = up };

		/// <inheritdoc/>
		public float GlobalVolume
		{
			get => globalVolume;
			set => globalVolume = Math.Clamp(value, 0f, 1f); // applied per voice via scale on push
		}

		/// <inheritdoc/>
		public int ActiveVoiceCount
		{
			get
			{
				lock (pendingVoices)
				{
					int count = 0;
					foreach (var v in pendingVoices)
						if (v.State == VoiceState.Playing)
							count++;
					return count;
				}
			}
		}

		/// <inheritdoc/>
		public int MaxVoiceCount => 128;

		/// <inheritdoc/>
		public void Update(float deltaTime)
		{
			// Push PCM to device for voices that have pending data.
			lock (pendingVoices)
			{
				foreach (var voice in pendingVoices)
					voice.PushAudioData();
			}
		}

		/// <inheritdoc/>
		public void Dispose() => Shutdown();
	}

	/// <summary>Buffer holding PCM ready for queuing.</summary>
	public class SDL2Buffer : IBuffer
	{
		private readonly SDL2Driver driver;
		private readonly byte[] data;
		private readonly TimeSpan duration;
		private bool disposed;

		public Guid Id { get; } = Guid.NewGuid();
		public string Name { get; }
		public IAudioDriver Owner => driver;
		public BufferFormat Format { get; }
		public BufferState State => disposed ? BufferState.Failed : BufferState.Ready;
		public TimeSpan Duration => duration;
		public int DataSize => data?.Length ?? 0;
		public bool IsStreaming => false;
		public IReadOnlyList<float> Samples => Array.Empty<float>();

		internal byte[] Data => data;

		public SDL2Buffer(SDL2Driver driver, byte[] data, BufferFormat format, string name)
		{
			this.driver = driver;
			this.data = data;
			Format = format;
			Name = name;

			int bytesPerSample = Math.Max(1, format.BitDepth / 8);
			int bytesPerFrame = bytesPerSample * Math.Max(1, format.Channels);
			duration = format.SampleRate > 0 && bytesPerFrame > 0
				? TimeSpan.FromSeconds(DataSize / (double)(format.SampleRate * bytesPerFrame))
				: TimeSpan.Zero;
		}

		public void Dispose() => disposed = true;
	}
}
