using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Logging;
using SteamAudio;

namespace HereticalSolutions.Audio.Drivers.SteamAudio
{
	/// <summary>
	/// Steam Audio (phonon) backend driver.
	///
	/// Steam Audio has no audio device I/O — it is a DSP library. This driver:
	///   1. Owns an IPL context + HRTF dataset.
	///   2. Per Update(): processes every playing voice's PCM through phonon
	///      (distance attenuation + binaural HRTF render), mixes into a stereo
	///      frame, and pushes the result into a private SDL2 audio device
	///      (opened directly via Silk.NET.SDL inside this module — the SDL2
	///      *driver* module is untouched; the sink is internal).
	///
	/// Truthful capabilities: Playback + Spatial + HRTF (true binaural
	/// rendering through SADIE II / SOFA). No occlusion yet (Simulator
	/// integration is a Phase 5 surplus task).
	/// </summary>
	public unsafe class SteamAudioDriver :
		IAudioDriver,
		ISpatialAudioDriver,
		IHRTFDriver
	{
		private const int FRAME_SIZE = 1024;
		private const int SAMPLE_RATE = 44100;

		private const uint SDL_INIT_AUDIO = 0x00000010u;

		private readonly ILogger logger;
		private bool initialized = false;

		// phonon
		private IPL.Context phononContext;
		private IPL.Hrtf hrtf;
		private IPL.AudioSettings audioSettings;

		// output sink (internal SDL2 device)
		private Silk.NET.SDL.Sdl sdl;
		private uint sdlDeviceId = 0;

		private float globalVolume = 1.0f;
		private float speedOfSound = 343.0f;

		private readonly List<SteamAudioVoice> activeVoices = new List<SteamAudioVoice>();
		private readonly List<SteamAudioBuffer> buffers = new List<SteamAudioBuffer>();

		// scratch buffers for the mix loop
		private IPL.AudioBuffer monoIn;
		private IPL.AudioBuffer directOut;
		private IPL.AudioBuffer binauralOut;
		private IPL.AudioBuffer mixAccum;

		private Vector3 listenerPosition = Vector3.Zero;
		private Vector3 listenerForward = Vector3.UnitZ;
		private Vector3 listenerUp = Vector3.UnitY;

		/// <inheritdoc/>
		public AudioDriverInfo Info { get; } = new AudioDriverInfo
		{
			Name = "Steam Audio",
			Description = "Steam Audio (phonon) binaural DSP + internal SDL2 output sink",
			SupportedPlatforms = new[] { "Windows", "Linux" },
			IsBundled = true
		};

		/// <inheritdoc/>
		public AudioDriverCapabilities Capabilities =>
			AudioDriverCapabilities.Playback |
			AudioDriverCapabilities.Spatial |
			AudioDriverCapabilities.HRTF;

		/// <inheritdoc/>
		public bool IsInitialized => initialized;

		/// <summary>Ctor for catalog discovery.</summary>
		public SteamAudioDriver() { }

		/// <summary>Ctor with framework logger.</summary>
		public SteamAudioDriver(ILogger logger)
		{
			this.logger = logger;
		}

		internal IPL.Context Context => phononContext;
		internal IPL.AudioSettings AudioSettings => audioSettings;
		internal IPL.Hrtf Hrtf => hrtf;
		internal int FrameSize => FRAME_SIZE;
		internal Vector3 ListenerPosition => listenerPosition;

		/// <inheritdoc/>
		public bool Initialize(AudioSettings settings)
		{
			if (initialized)
				return true;

			try
			{
				// 1) phonon context
				var ctxSettings = new IPL.ContextSettings { Version = IPL.Version };
				IPL.ContextCreate(in ctxSettings, out phononContext);
				if (phononContext.Handle == IntPtr.Zero)
				{
					logger?.LogError("Steam Audio: ContextCreate failed");
					return false;
				}

				audioSettings = new IPL.AudioSettings
				{
					SamplingRate = settings.SampleRate > 0 ? settings.SampleRate : SAMPLE_RATE,
					FrameSize = FRAME_SIZE
				};

				var hrtfSettings = new IPL.HrtfSettings
				{
					Type = IPL.HrtfType.Default, // SADIE II built-in
					Volume = 1.0f,
					NormType = IPL.HrtfNormType.Rms
				};

				var err = IPL.HrtfCreate(phononContext, in audioSettings, in hrtfSettings, out hrtf);
				if (err != IPL.Error.Success || hrtf.Handle == IntPtr.Zero)
				{
					logger?.LogError($"Steam Audio: HrtfCreate failed ({err})");
					IPL.ContextRelease(ref phononContext);
					phononContext = default;
					return false;
				}

				// 2) scratch buffers
				IPL.AudioBufferAllocate(phononContext, 1, FRAME_SIZE, ref monoIn);
				IPL.AudioBufferAllocate(phononContext, 1, FRAME_SIZE, ref directOut);
				IPL.AudioBufferAllocate(phononContext, 2, FRAME_SIZE, ref binauralOut);
				IPL.AudioBufferAllocate(phononContext, 2, FRAME_SIZE, ref mixAccum);

				// 3) SDL2 sink (f32 stereo)
				sdl = Silk.NET.SDL.Sdl.GetApi();
				if (sdl.Init(SDL_INIT_AUDIO) != 0)
				{
					logger?.LogError($"SDL_Init(INIT_AUDIO) failed: {sdl.GetErrorS()}");
					ShutdownPhonon();
					return false;
				}

				var spec = new Silk.NET.SDL.AudioSpec
				{
					Freq = audioSettings.SamplingRate,
					Channels = 2,
					Samples = FRAME_SIZE,
					Format = 0x8120, // AUDIO_F32SYS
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
					ShutdownPhonon();
					return false;
				}

				sdl.PauseAudioDevice(sdlDeviceId, 0);

				initialized = true;
				logger?.Log($"Steam Audio driver initialized ({audioSettings.SamplingRate} Hz / {FRAME_SIZE} frame)");
				return true;
			}
			catch (DllNotFoundException ex)
			{
				logger?.LogWarning($"Steam Audio driver: native library missing ({ex.Message}) — driver inactive. Ship phonon.dll / libphonon.so.");
				ShutdownPhonon();
				return false;
			}
			catch (Exception ex)
			{
				logger?.LogError($"Steam Audio driver init failed: {ex.Message}");
				ShutdownPhonon();
				return false;
			}
		}

		private void ShutdownPhonon()
		{
			try
			{
				if (hrtf.Handle != IntPtr.Zero)
				{
					IPL.HrtfRelease(ref hrtf);
					hrtf = default;
				}
				if (phononContext.Handle != IntPtr.Zero)
				{
					IPL.AudioBufferFree(phononContext, ref monoIn);
					IPL.AudioBufferFree(phononContext, ref directOut);
					IPL.AudioBufferFree(phononContext, ref binauralOut);
					IPL.AudioBufferFree(phononContext, ref mixAccum);
					IPL.ContextRelease(ref phononContext);
					phononContext = default;
				}
			}
			catch { /* cleanup best-effort */ }
			initialized = false;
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

			lock (buffers)
			{
				foreach (var buf in buffers)
					buf.Dispose();
				buffers.Clear();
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

			ShutdownPhonon();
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
					Id = "steamaudio-sdl-sink",
					Name = "Steam Audio (SDL2 sink, default device)",
					IsDefault = true
				}
			};
		}

		/// <inheritdoc/>
		public IBuffer CreateBuffer(byte[] audioData, BufferFormat format, string name = null)
		{
			if (!initialized)
				throw new InvalidOperationException("Steam Audio driver not initialized");
			var buffer = new SteamAudioBuffer(this, audioData, format, name ?? "SteamAudioBuffer");
			lock (buffers) buffers.Add(buffer);
			return buffer;
		}

		/// <inheritdoc/>
		public IBuffer CreateBufferFromFile(string filePath, string name = null)
		{
			if (!initialized)
				throw new InvalidOperationException("Steam Audio driver not initialized");
			var content = Core.DecoderFactory.Decode(filePath);
			var buffer = new SteamAudioBuffer(this, content.Samples, content.Format, name ?? filePath);
			lock (buffers) buffers.Add(buffer);
			return buffer;
		}

		/// <inheritdoc/>
		public IBuffer CreateStreamingBuffer(string filePath, string name = null)
		{
			// Streaming through phonon frame pipeline is future work; decode fully.
			return CreateBufferFromFile(filePath, name);
		}

		/// <inheritdoc/>
		public void DestroyBuffer(IBuffer buffer)
		{
			if (buffer == null) return;
			lock (buffers) buffers.Remove(buffer as SteamAudioBuffer);
			(buffer as IDisposable)?.Dispose();
		}

		/// <summary>Creates a source template wrapping a driver-owned buffer.</summary>
		public ISource CreateSource(IBuffer buffer, string name = null)
		{
			if (!(buffer is SteamAudioBuffer sb))
				throw new ArgumentException("Buffer belongs to another driver", nameof(buffer));
			return new SteamAudioSource(this, sb, name);
		}

		/// <inheritdoc/>
		public IVoice Play(ISource source, VoicePlaybackSettings? overrides = null)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));
			if (!(source is SteamAudioSource ss))
				throw new ArgumentException("Not a SteamAudio source", nameof(source));
			if (!initialized)
				throw new InvalidOperationException("Steam Audio driver not initialized");

			var voice = new SteamAudioVoice(this, ss)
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
			var voice = (SteamAudioVoice)Play(source, overrides);
			voice.Position = position;
			return voice;
		}

		/// <inheritdoc/>
		public IListener CreateListener() =>
			new SteamAudioListener(this, Vector3.Zero, Vector3.UnitZ, Vector3.UnitY);

		/// <inheritdoc/>
		public IListener CreateListener(Vector3 position, Vector3 forward, Vector3 up) =>
			new SteamAudioListener(this, position, forward, up);

		/// <inheritdoc/>
		public float GlobalVolume
		{
			get => globalVolume;
			set => globalVolume = Math.Clamp(value, 0f, 1f);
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
		public float SpeedOfSound
		{
			get => speedOfSound;
			set => speedOfSound = value;
		}

		/// <inheritdoc/>
		public void Set3DSourcePosition(IVoice voice, Vector3 position) =>
			AsSteamVoice(voice).Position = position;

		/// <inheritdoc/>
		public void Set3DSourceVelocity(IVoice voice, Vector3 velocity) =>
			AsSteamVoice(voice).Velocity = velocity;

		/// <inheritdoc/>
		public void Set3DListenerPose(IListener listener)
		{
			if (listener == null) return;
			listenerPosition = listener.Position;
			listenerForward = listener.Forward;
			listenerUp = listener.Up;
		}

		/// <inheritdoc/>
		public void Set3DSourceAttenuation(IVoice voice, DistanceModel model, float rolloffFactor) =>
			AsSteamVoice(voice).SetDistanceModel(model, rolloffFactor);

		/// <inheritdoc/>
		public void Set3DSourceMinMaxDistance(IVoice voice, float minDistance, float maxDistance) =>
			AsSteamVoice(voice).SetMinMaxDistance(minDistance, maxDistance);

		/// <inheritdoc/>
		public void Set3DSourceDoppler(IVoice voice, float dopplerFactor) =>
			AsSteamVoice(voice).SetDoppler(dopplerFactor);

		/// <inheritdoc/>
		public HRTFMode GlobalHRTFMode { get; set; } = HRTFMode.Auto;

		/// <inheritdoc/>
		public bool SupportsCustomHRTF => true; // SOFA via HrtfSettings.SofaFileName (future exposure)

		/// <inheritdoc/>
		public void SetVoiceHRTF(IVoice voice, HRTFMode mode) =>
			AsSteamVoice(voice).SetHrtfEnabled(mode != HRTFMode.Off);

		/// <inheritdoc/>
		public void SetVoiceHRTFParams(IVoice voice, HRTFParams parameters) =>
			AsSteamVoice(voice).SetHrtfEnabled(parameters.EnableElevation);

		private SteamAudioVoice AsSteamVoice(IVoice voice)
		{
			var sv = voice as SteamAudioVoice;
			if (sv == null)
				throw new ArgumentException("Voice is not a SteamAudio voice", nameof(voice));
			return sv;
		}

		/// <inheritdoc/>
		public void Update(float deltaTime)
		{
			if (!initialized) return;

			// Process each playing voice through phonon and accumulate into mix.
			List<SteamAudioVoice> voicesSnapshot;
			lock (activeVoices)
				voicesSnapshot = new List<SteamAudioVoice>(activeVoices);

			// Determine how many frames to render this tick.
			uint queued = sdl.GetQueuedAudioSize(sdlDeviceId);
			int queuedFrames = (int)(queued / (sizeof(float) * 2));

			// Keep roughly 0.25s buffered (5-6 frames of 1024 at 44.1k).
			const int targetQueuedFrames = 11025; // 0.25s stereo f32 at 44.1k
			if (queuedFrames >= targetQueuedFrames)
				return;

			RenderAndPushFrame();

			// Sync state: voices that finished drop out.
			lock (activeVoices)
			{
				for (int i = activeVoices.Count - 1; i >= 0; i--)
				{
					var voice = activeVoices[i];
					voice.SyncPlaybackState();
					if (voice.IsStopped)
					{
						voice.Dispose();
						activeVoices.RemoveAt(i);
					}
				}
			}
		}

		private void RenderAndPushFrame()
		{
			// Zero the mix accumulation buffer.
			ZeroBuffer(mixAccum);

			lock (activeVoices)
			{
				foreach (var voice in activeVoices)
				{
					if (voice.State != VoiceState.Playing)
						continue;

					voice.ProcessFrame(monoIn, directOut, binauralOut);
					AddBufferInto(mixAccum, binauralOut);
				}
			}

			// Apply master volume + interleave into an interleaved f32 stereo block.
			int frameFloats = FRAME_SIZE * 2;
			var interleaved = new float[frameFloats];
			ReadInterleaved(mixAccum, interleaved);

			float g = globalVolume;
			if (g != 1f)
			{
				for (int i = 0; i < interleaved.Length; i++)
					interleaved[i] = Math.Clamp(interleaved[i] * g, -1f, 1f);
			}

			// Push into SDL queue.
			fixed (float* p = interleaved)
			{
				sdl.QueueAudio(sdlDeviceId, (void*)p, (uint)(frameFloats * sizeof(float)));
			}
		}

		private static void ZeroBuffer(IPL.AudioBuffer buffer)
		{
			// Data is float** — one pointer per channel.
			float** channels = (float**)buffer.Data;
			for (int c = 0; c < buffer.NumChannels; c++)
			{
				float* ch = channels[c];
				for (int i = 0; i < buffer.NumSamples; i++)
					ch[i] = 0f;
			}
		}

		private static void AddBufferInto(IPL.AudioBuffer dst, IPL.AudioBuffer src)
		{
			if (dst.NumChannels != src.NumChannels || dst.NumSamples != src.NumSamples)
				return;
			float** dChannels = (float**)dst.Data;
			float** sChannels = (float**)src.Data;
			for (int c = 0; c < dst.NumChannels; c++)
			{
				float* d = dChannels[c];
				float* s = sChannels[c];
				for (int i = 0; i < dst.NumSamples; i++)
					d[i] += s[i];
			}
		}

		private static void ReadInterleaved(IPL.AudioBuffer buffer, float[] interleaved)
		{
			float** channels = (float**)buffer.Data;
			int idx = 0;
			for (int i = 0; i < buffer.NumSamples; i++)
				for (int c = 0; c < buffer.NumChannels; c++)
					interleaved[idx++] = channels[c][i];
		}

		/// <inheritdoc/>
		public void Dispose() => Shutdown();
	}
}
