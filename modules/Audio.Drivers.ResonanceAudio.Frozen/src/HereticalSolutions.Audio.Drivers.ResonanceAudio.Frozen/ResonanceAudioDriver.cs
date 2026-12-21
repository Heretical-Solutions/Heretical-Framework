using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen
{
	/// <summary>
	/// Registers the Resonance Audio (Frozen) driver with the audio driver catalog.
	/// </summary>
	public static class ResonanceAudioDriverRegistration
	{
		/// <summary>Registers the driver. Idempotent.</summary>
		public static void Register()
		{
			Core.DriverCatalog.RegisterDriverType(typeof(ResonanceAudioDriver));
		}
	}

	/// <summary>
	/// Resonance Audio backend driver — frozen upstream, fork-built binary.
	///
	/// Architecture (verified against the fork's resonance_audio_api.h):
	/// pure DSP renderer — no device I/O. Per Update():
	///   1. each playing voice pushes its next PCM block via SetInterleavedBuffer
	///   2. FillInterleavedOutput renders the stereo mix
	///   3. mix pushed to a private SDL2 sink (same pattern as SteamAudio driver)
	///
	/// Truthful capabilities: Playback + Spatial + HRTF (real binaural render).
	/// </summary>
	public unsafe class ResonanceAudioDriver :
		IAudioDriver,
		ISpatialAudioDriver,
		IHRTFDriver
	{
		private const int FRAME_SIZE = 512;
		private const int SAMPLE_RATE = 44100;
		private const uint SDL_INIT_AUDIO = 0x00000010u;

		private readonly ILogger logger;
		private bool initialized = false;
		private IntPtr apiHandle = IntPtr.Zero;

		private Silk.NET.SDL.Sdl sdl;
		private uint sdlDeviceId = 0;

		private float globalVolume = 1.0f;
		private float speedOfSound = 343.0f;

		private readonly List<ResonanceVoice> activeVoices = new List<ResonanceVoice>();
		private readonly List<ResonanceBuffer> buffers = new List<ResonanceBuffer>();

		private Vector3 listenerPosition = Vector3.Zero;
		private Vector3 listenerForward = Vector3.UnitZ;
		private Vector3 listenerUp = Vector3.UnitY;

		private float[] mixBuffer;
		private float[] outBuffer;

		/// <inheritdoc/>
		public AudioDriverInfo Info { get; } = new AudioDriverInfo
		{
			Name = "Resonance Audio (Frozen)",
			Description = "Resonance Audio binaural DSP (fork-built binary) + internal SDL2 sink",
			SupportedPlatforms = new[] { "Windows", "Linux" },
			IsBundled = false
		};

		/// <inheritdoc/>
		public AudioDriverCapabilities Capabilities =>
			AudioDriverCapabilities.Playback |
			AudioDriverCapabilities.Spatial |
			AudioDriverCapabilities.HRTF;

		/// <inheritdoc/>
		public bool IsInitialized => initialized;

		internal IntPtr Api => apiHandle;
		internal int FrameSize => FRAME_SIZE;
		internal Vector3 ListenerPosition => listenerPosition;

		/// <summary>Ctor for catalog discovery.</summary>
		public ResonanceAudioDriver() { }

		/// <summary>Ctor with framework logger.</summary>
		public ResonanceAudioDriver(ILogger logger)
		{
			this.logger = logger;
		}

		/// <inheritdoc/>
		public bool Initialize(AudioSettings settings)
		{
			if (initialized) return true;

			try
			{
				apiHandle = ResonanceNative.ResonanceAudio_CreateApi(
					2, FRAME_SIZE,
					settings.SampleRate > 0 ? settings.SampleRate : SAMPLE_RATE);

				if (apiHandle == IntPtr.Zero)
				{
					logger?.LogError("Resonance Audio: CreateApi returned null");
					return false;
				}

				// SDL2 sink (f32 stereo)
				sdl = Silk.NET.SDL.Sdl.GetApi();
				if (sdl.Init(SDL_INIT_AUDIO) != 0)
				{
					logger?.LogError($"SDL_Init failed: {sdl.GetErrorS()}");
					ResonanceNative.ResonanceAudio_Destroy(apiHandle);
					apiHandle = IntPtr.Zero;
					return false;
				}

				var spec = new Silk.NET.SDL.AudioSpec
				{
					Freq = settings.SampleRate > 0 ? settings.SampleRate : SAMPLE_RATE,
					Channels = 2,
					Samples = FRAME_SIZE,
					Format = 0x8120,
					Silence = 0,
					Padding = 0,
					Size = 0,
					Callback = default,
					Userdata = null
				};

				sdlDeviceId = sdl.OpenAudioDevice((string)null, 0, &spec, null, 0);
				if (sdlDeviceId == 0)
				{
					logger?.LogError($"SDL_OpenAudioDevice failed: {sdl.GetErrorS()}");
					ResonanceNative.ResonanceAudio_Destroy(apiHandle);
					apiHandle = IntPtr.Zero;
					return false;
				}

				sdl.PauseAudioDevice(sdlDeviceId, 0);

				mixBuffer = new float[FRAME_SIZE * 2];
				outBuffer = new float[FRAME_SIZE * 2];

				initialized = true;
				logger?.Log("Resonance Audio driver initialized (fork build, binaural high quality)");
				return true;
			}
			catch (DllNotFoundException)
			{
				logger?.LogWarning("Resonance Audio: native library 'resonanceaudio' not found — driver inactive.");
				return false;
			}
			catch (EntryPointNotFoundException ex)
			{
				logger?.LogError($"Resonance Audio: export mismatch ({ex.Message}).");
				return false;
			}
			catch (Exception ex)
			{
				logger?.LogError($"Resonance Audio init failed: {ex.Message}");
				return false;
			}
		}

		/// <inheritdoc/>
		public void Shutdown()
		{
			if (!initialized) return;

			lock (activeVoices)
			{
				foreach (var voice in activeVoices)
					voice.Dispose();
				activeVoices.Clear();
			}

			try
			{
				if (sdl != null && sdlDeviceId != 0)
				{
					sdl.CloseAudioDevice(sdlDeviceId);
					sdlDeviceId = 0;
				}
				sdl?.QuitSubSystem(SDL_INIT_AUDIO);
			}
			catch { }

			if (apiHandle != IntPtr.Zero)
			{
				ResonanceNative.ResonanceAudio_Destroy(apiHandle);
				apiHandle = IntPtr.Zero;
			}
			initialized = false;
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
				new AudioDeviceInfo { Id = "resonance-sdl-sink", Name = "Resonance Audio (SDL2 sink)", IsDefault = true }
			};
		}

		/// <inheritdoc/>
		public IBuffer CreateBuffer(byte[] audioData, BufferFormat format, string name = null)
		{
			if (!initialized)
				throw new InvalidOperationException("Resonance Audio driver not initialized");
			var buffer = new ResonanceBuffer(this, audioData, format, name ?? "ResonanceBuffer");
			lock (buffers) buffers.Add(buffer);
			return buffer;
		}

		/// <inheritdoc/>
		public IBuffer CreateBufferFromFile(string filePath, string name = null)
		{
			if (!initialized)
				throw new InvalidOperationException("Resonance Audio driver not initialized");
			var content = Core.DecoderFactory.Decode(filePath);
			var buffer = new ResonanceBuffer(this, content.Samples, content.Format, name ?? filePath);
			lock (buffers) buffers.Add(buffer);
			return buffer;
		}

		/// <inheritdoc/>
		public IBuffer CreateStreamingBuffer(string filePath, string name = null) =>
			CreateBufferFromFile(filePath, name);

		/// <inheritdoc/>
		public void DestroyBuffer(IBuffer buffer)
		{
			if (buffer == null) return;
			lock (buffers) buffers.Remove(buffer as ResonanceBuffer);
			(buffer as IDisposable)?.Dispose();
		}

		/// <inheritdoc/>
		public ISource CreateSource(IBuffer buffer, string name = null)
		{
			if (!(buffer is ResonanceBuffer rb))
				throw new ArgumentException("Buffer belongs to another driver", nameof(buffer));
			return new ResonanceSource(this, rb, name);
		}

		/// <inheritdoc/>
		public IVoice Play(ISource source, VoicePlaybackSettings? overrides = null)
		{
			if (source == null) throw new ArgumentNullException(nameof(source));
			if (!(source is ResonanceSource rs))
				throw new ArgumentException("Not a Resonance source", nameof(source));
			if (!initialized)
				throw new InvalidOperationException("Resonance Audio driver not initialized");

			var voice = new ResonanceVoice(this, rs)
			{
				Volume = overrides?.Volume ?? source.DefaultVolume,
				Pitch = overrides?.Pitch ?? source.DefaultPitch
			};
			if (overrides.HasValue)
				voice.SetPlaybackMode(overrides.Value.Mode);
			voice.Play();
			lock (activeVoices) activeVoices.Add(voice);
			return voice;
		}

		/// <inheritdoc/>
		public IVoice PlayAt(ISource source, Vector3 position, VoicePlaybackSettings? overrides = null)
		{
			var voice = (ResonanceVoice)Play(source, overrides);
			voice.Position = position;
			return voice;
		}

		/// <inheritdoc/>
		public IListener CreateListener() =>
			new ResonanceListener(this, Vector3.Zero, Vector3.UnitZ, Vector3.UnitY);

		/// <inheritdoc/>
		public IListener CreateListener(Vector3 position, Vector3 forward, Vector3 up) =>
			new ResonanceListener(this, position, forward, up);

		/// <inheritdoc/>
		public float GlobalVolume
		{
			get => globalVolume;
			set
			{
				globalVolume = Math.Clamp(value, 0f, 1f);
				if (initialized)
					ResonanceNative.ResonanceAudio_SetMasterVolume(apiHandle, globalVolume);
			}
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
		public int MaxVoiceCount => 64;

		// ──────────── ISpatialAudioDriver / IHRTFDriver ────────────

		/// <inheritdoc/>
		public float SpeedOfSound { get => speedOfSound; set => speedOfSound = value; }

		/// <inheritdoc/>
		public void Set3DSourcePosition(IVoice voice, Vector3 position) => AsResonance(voice).Position = position;

		/// <inheritdoc/>
		public void Set3DSourceVelocity(IVoice voice, Vector3 velocity) => AsResonance(voice).Velocity = velocity;

		/// <inheritdoc/>
		public void Set3DListenerPose(IListener listener)
		{
			if (listener == null || !initialized) return;
			listenerPosition = listener.Position;
			listenerForward = listener.Forward;
			listenerUp = listener.Up;

			ResonanceNative.ResonanceAudio_SetHeadPosition(apiHandle, listenerPosition.X, listenerPosition.Y, listenerPosition.Z);
			// Quaternion from forward/up
			Vector3 f = Vector3.Normalize(listener.Forward);
			Vector3 u = Vector3.Normalize(listener.Up);
			Vector3 r = Vector3.Cross(u, f);
			var m = new Matrix4x4(
				r.X, u.X, f.X, 0,
				r.Y, u.Y, f.Y, 0,
				r.Z, u.Z, f.Z, 0,
				0, 0, 0, 1);
			var q = Quaternion.CreateFromRotationMatrix(m);
			ResonanceNative.ResonanceAudio_SetHeadRotation(apiHandle, q.X, q.Y, q.Z, q.W);
		}

		/// <inheritdoc/>
		public void Set3DSourceAttenuation(IVoice voice, DistanceModel model, float rolloffFactor) { }

		/// <inheritdoc/>
		public void Set3DSourceMinMaxDistance(IVoice voice, float minDistance, float maxDistance) { }

		/// <inheritdoc/>
		public void Set3DSourceDoppler(IVoice voice, float dopplerFactor) { }

		/// <inheritdoc/>
		public HRTFMode GlobalHRTFMode { get; set; } = HRTFMode.Auto;

		/// <inheritdoc/>
		public bool SupportsCustomHRTF => false;

		/// <inheritdoc/>
		public void SetVoiceHRTF(IVoice voice, HRTFMode mode) { /* per-source render mode is fixed at creation */ }

		/// <inheritdoc/>
		public void SetVoiceHRTFParams(IVoice voice, HRTFParams parameters) { }

		private ResonanceVoice AsResonance(IVoice voice)
		{
			var rv = voice as ResonanceVoice;
			if (rv == null)
				throw new ArgumentException("Voice is not a Resonance voice", nameof(voice));
			return rv;
		}

		/// <inheritdoc/>
		public void Update(float deltaTime)
		{
			if (!initialized) return;

			// Keep ~0.25s queued in the sink
			uint queued = sdl.GetQueuedAudioSize(sdlDeviceId);
			int queuedFrames = (int)(queued / (sizeof(float) * 2));
			if (queuedFrames >= 11025)
				return;

			// 1) push source PCM blocks
			lock (activeVoices)
			{
				foreach (var voice in activeVoices)
					if (voice.State == VoiceState.Playing)
						voice.PushNextFrame();
			}

			// 2) render mix
			fixed (float* outP = outBuffer)
			{
				ResonanceNative.ResonanceAudio_FillInterleavedOutputFloat(
					apiHandle, 2, FRAME_SIZE, outP);
			}

			// 3) push to SDL sink
			fixed (float* outP = outBuffer)
			{
				sdl.QueueAudio(sdlDeviceId, (void*)outP, (uint)(outBuffer.Length * sizeof(float)));
			}

			// 4) reclaim finished voices
			lock (activeVoices)
			{
				for (int i = activeVoices.Count - 1; i >= 0; i--)
				{
					var voice = activeVoices[i];
					if (voice.IsStopped)
					{
						voice.Dispose();
						activeVoices.RemoveAt(i);
					}
				}
			}
		}

		/// <inheritdoc/>
		public void Dispose() => Shutdown();
	}
}
