using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio.Core;
using HereticalSolutions.Logging;
using Silk.NET.OpenAL;

namespace HereticalSolutions.Audio.Drivers.OpenALSoft
{
	/// <summary>
	/// OpenAL-Soft backend driver (real implementation).
	/// Owns the AL device + ALC context, manages buffers/sources, exposes
	/// capability facets: spatial (3D positioning), HRTF (AL_SOFT_source_spatialize),
	/// device enumeration. Streaming/EFX/loopback are Phase 4+ tasks.
	/// </summary>
	public unsafe class OpenALSoftDriver :
		IAudioDriver,
		ISpatialAudioDriver,
		IHRTFDriver,
		IDeviceEnumerationDriver
	{
		// AL_SOFT_source_spatialize (alext.h)
		internal const int AL_SOURCE_SPATIALIZE_SOFT = 0x1214;

		private AL al;
		private ALContext alc;
		private Silk.NET.OpenAL.Device* device;
		private Silk.NET.OpenAL.Context* context;

		private bool initialized = false;
		private readonly ILogger logger;
		private float globalVolume = 1.0f;

		private readonly List<OpenALSoftVoice> activeVoices = new List<OpenALSoftVoice>();
		private readonly List<OpenALSoftBuffer> buffers = new List<OpenALSoftBuffer>();

		private bool hrtfAvailable = false;

		/// <inheritdoc/>
		public AudioDriverInfo Info { get; } = new AudioDriverInfo
		{
			Name = "OpenAL-Soft",
			Description = "OpenAL-Soft backend via Silk.NET (HRTF-capable, LGPL dynamic)",
			SupportedPlatforms = new[] { "Windows", "macOS", "Linux", "Android" },
			IsBundled = true
		};

		/// <inheritdoc/>
		public AudioDriverCapabilities Capabilities
		{
			get
			{
				var caps = AudioDriverCapabilities.Playback |
						  AudioDriverCapabilities.Spatial |
						  AudioDriverCapabilities.DeviceEnum;
				if (hrtfAvailable)
					caps |= AudioDriverCapabilities.HRTF;
				return caps;
			}
		}

		/// <inheritdoc/>
		public bool IsInitialized => initialized;

		internal AL GetAl() => al;

		/// <summary>Ctor for catalog discovery.</summary>
		public OpenALSoftDriver() { }

		/// <summary>Ctor with framework logger.</summary>
		public OpenALSoftDriver(ILogger logger)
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
				al = AL.GetApi();
				alc = ALContext.GetApi();

				device = alc.OpenDevice((string)null);
				if (device == null)
				{
					logger?.LogError("OpenAL-Soft: failed to open default device");
					return false;
				}

				context = alc.CreateContext(device, (int*)null);
				if (context == null)
				{
					logger?.LogError("OpenAL-Soft: failed to create context");
					alc.CloseDevice(device);
					device = null;
					return false;
				}

				alc.MakeContextCurrent(context);

				// Detect HRTF extension — AL_SOFT_source_spatialize is queried against the
				// AL extension registry (AL_EXTENSIONS) not ALC. Some stacks expose it there.
				hrtfAvailable = false;
				try
				{
					hrtfAvailable = al.IsExtensionPresent("AL_SOFT_source_spatialize");
				}
				catch { }

				// Fallback via ALC extension string (works on some OpenAL-Soft builds).
				if (!hrtfAvailable)
				{
					try
					{
						string exts = alc.GetContextProperty(device, GetContextString.Extensions);
						if (!string.IsNullOrEmpty(exts))
						{
							foreach (var part in exts.Split(' '))
							{
								if (string.Equals(part, "AL_SOFT_source_spatialize", System.StringComparison.OrdinalIgnoreCase))
								{
									hrtfAvailable = true;
									break;
								}
							}
						}
					}
					catch { }
				}

				initialized = true;
				logger?.Log(
					$"OpenAL-Soft initialized (HRTF extension: {(hrtfAvailable ? "available" : "absent")})");
				return true;
			}
			catch (Exception ex)
			{
				logger?.LogError($"OpenAL-Soft init failed: {ex.Message}");
				SafeCleanup();
				return false;
			}
		}

		private void SafeCleanup()
		{
			try
			{
				if (context != null)
				{
					alc.DestroyContext(context);
					context = null;
				}
				if (device != null)
				{
					alc.CloseDevice(device);
					device = null;
				}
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

			SafeCleanup();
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
			var result = new List<AudioDeviceInfo>();
			if (!initialized)
				return result;

			// ALC_ENUMERATION_EXT-style device names are obtained with ALC_DEVICE_SPECIFIER.
			// Silk's GetContextString.DeviceSpecifier maps to ALC_DEVICE_SPECIFIER. We take
			// the default device name plus attempt an extension list; if the extension
			// enumeration isn't supported, we return the active device's name only.
			string deviceName = null;
			try
			{
				deviceName = alc.GetContextProperty(device, GetContextString.DeviceSpecifier);
			}
			catch { }

			result.Add(new AudioDeviceInfo
			{
				Id = "openalsoft-current",
				Name = string.IsNullOrEmpty(deviceName) ? "OpenAL-Soft Device" : deviceName,
				IsDefault = true
			});
			return result;
		}

		/// <inheritdoc/>
#pragma warning disable CS0067 // event declared, raised externally by some drivers
		public event EventHandler<AudioDevicesChangedEventArgs> DevicesChanged;
#pragma warning restore CS0067

		/// <inheritdoc/>
		public bool SetDefaultDevice(AudioDeviceInfo deviceInfo)
		{
			// Device hot-swap is future work (requires migrating all buffers/sources).
			logger?.Log($"OpenAL-Soft: SetDefaultDevice to '{deviceInfo.Name}' requested (no-op)");
			return initialized;
		}

		/// <inheritdoc/>
		public AudioDeviceInfo GetDefaultDevice()
		{
			var list = EnumerateDevices();
			foreach (var d in list)
				if (d.IsDefault)
					return d;
			return list.Count > 0 ? list[0] : new AudioDeviceInfo();
		}

		/// <inheritdoc/>
		public IBuffer CreateBuffer(byte[] audioData, BufferFormat format, string name = null)
		{
			if (!initialized)
				throw new InvalidOperationException("OpenAL-Soft driver not initialized");

			var buffer = new OpenALSoftBuffer(this, audioData, format, name ?? "OpenALSoftBuffer");
			lock (buffers)
				buffers.Add(buffer);
			return buffer;
		}

		/// <inheritdoc/>
		public IBuffer CreateBufferFromFile(string filePath, string name = null)
		{
			if (!initialized)
				throw new InvalidOperationException("OpenAL-Soft driver not initialized");

			var content = DecoderFactory.Decode(filePath);
			var buffer = new OpenALSoftBuffer(this, content.Samples, content.Format, name ?? filePath);
			lock (buffers)
				buffers.Add(buffer);
			return buffer;
		}

		/// <inheritdoc/>
		public IBuffer CreateStreamingBuffer(string filePath, string name = null)
		{
			// Streaming via buffer-queueing is future work.
			return CreateBufferFromFile(filePath, name);
		}

		/// <inheritdoc/>
		public void DestroyBuffer(IBuffer buffer)
		{
			if (buffer == null) return;
			lock (buffers)
				buffers.Remove(buffer as OpenALSoftBuffer);
			(buffer as IDisposable)?.Dispose();
		}

		/// <inheritdoc/>
		public IVoice Play(ISource source, VoicePlaybackSettings? overrides = null)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));
			if (!(source is OpenALSoftSource))
				throw new ArgumentException("Not an OpenALSoft source", nameof(source));

			var voice = new OpenALSoftVoice(this, (OpenALSoftSource)source)
			{
				Volume = overrides?.Volume ?? source.DefaultVolume,
				Pitch = overrides?.Pitch ?? source.DefaultPitch
			};

			if (overrides.HasValue && overrides.Value.Mode != PlaybackMode.OneShot)
				voice.SetPlaybackMode(overrides.Value.Mode);

			voice.Play();
			lock (activeVoices)
				activeVoices.Add(voice);
			return voice;
		}

		/// <inheritdoc/>
		public IVoice PlayAt(ISource source, Vector3 position, VoicePlaybackSettings? overrides = null)
		{
			var voice = (OpenALSoftVoice)Play(source, overrides);
			Set3DSourcePosition(voice, position);
			return voice;
		}

		/// <summary>
		/// Creates an OpenAL-Soft source template wrapping a buffer owned by this driver.
		/// </summary>
		public ISource CreateSource(IBuffer buffer, string name = null)
		{
			if (!initialized)
				throw new InvalidOperationException("OpenAL-Soft driver not initialized");
			if (!(buffer is OpenALSoftBuffer))
				throw new ArgumentException("Buffer belongs to another driver", nameof(buffer));

			return new OpenALSoftSource(this, buffer, name);
		}

		/// <inheritdoc/>
		public IListener CreateListener() =>
			new OpenALSoftListener(this, Vector3.Zero, Vector3.UnitZ, Vector3.UnitY);

		/// <inheritdoc/>
		public IListener CreateListener(Vector3 position, Vector3 forward, Vector3 up) =>
			new OpenALSoftListener(this, position, forward, up);

		// IAudioDriver.GlobalVolume — persisted; effective apply goes through listener gain
		/// <inheritdoc/>
		public float GlobalVolume
		{
			get => globalVolume;
			set
			{
				globalVolume = Math.Clamp(value, 0.0f, 1.0f);
				if (initialized)
					al.SetListenerProperty(ListenerFloat.Gain, globalVolume);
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
		public int MaxVoiceCount => 128;

		// ──────────── ISpatialAudioDriver ────────────

		private float speedOfSound = 343.0f;

		/// <inheritdoc/>
		public float SpeedOfSound
		{
			get => speedOfSound;
			set
			{
				speedOfSound = value;
				if (initialized)
					al.SpeedOfSound(value);
			}
		}

		/// <inheritdoc/>
		public void Set3DSourcePosition(IVoice voice, Vector3 position) =>
			AsOpenALVoice(voice).Position = position;

		/// <inheritdoc/>
		public void Set3DSourceVelocity(IVoice voice, Vector3 velocity) =>
			AsOpenALVoice(voice).Velocity = velocity;

		/// <inheritdoc/>
		public void Set3DListenerPose(IListener listener)
		{
			if (!initialized || listener == null) return;
			al.SetListenerProperty(ListenerVector3.Position, listener.Position.X, listener.Position.Y, listener.Position.Z);
			al.SetListenerProperty(ListenerVector3.Velocity, listener.Velocity.X, listener.Velocity.Y, listener.Velocity.Z);
			SetListenerOrientation(listener.Forward, listener.Up);
		}

		private void SetListenerOrientation(Vector3 forward, Vector3 up)
		{
			float[] data = new[]
			{
				forward.X, forward.Y, forward.Z,
				up.X, up.Y, up.Z
			};
			fixed (float* p = data)
			{
				al.SetListenerProperty(ListenerFloatArray.Orientation, p);
			}
		}

		/// <inheritdoc/>
		public void Set3DSourceAttenuation(IVoice voice, DistanceModel model, float rolloffFactor) =>
			AsOpenALVoice(voice).SetDistanceModel(model, rolloffFactor);

		/// <inheritdoc/>
		public void Set3DSourceMinMaxDistance(IVoice voice, float minDistance, float maxDistance) =>
			AsOpenALVoice(voice).SetMinMaxDistance(minDistance, maxDistance);

		/// <inheritdoc/>
		public void Set3DSourceDoppler(IVoice voice, float dopplerFactor) =>
			AsOpenALVoice(voice).SetDoppler(dopplerFactor);

		private OpenALSoftVoice AsOpenALVoice(IVoice voice)
		{
			var ov = voice as OpenALSoftVoice;
			if (ov == null)
				throw new ArgumentException("Voice is not an OpenALSoft voice", nameof(voice));
			return ov;
		}

		// ──────────── IHRTFDriver ────────────

		/// <inheritdoc/>
		public HRTFMode GlobalHRTFMode { get; set; } = HRTFMode.Auto;

		/// <inheritdoc/>
		public bool SupportsCustomHRTF => false; // SOFA loading via OpenAL-Soft's own config, future work

		/// <inheritdoc/>
		public void SetVoiceHRTF(IVoice voice, HRTFMode mode)
		{
			if (!hrtfAvailable) return;
			AsOpenALVoice(voice).SetSpatialization(mode != HRTFMode.Off);
		}

		/// <inheritdoc/>
		public void SetVoiceHRTFParams(IVoice voice, HRTFParams parameters)
		{
			// AL_SOFT spatialization is binary on/off.
			SetVoiceHRTF(voice, parameters.EnableElevation ? HRTFMode.Auto : HRTFMode.Off);
		}

		// ──────────── Voice housekeeping ────────────

		/// <inheritdoc/>
		public void Update(float deltaTime)
		{
			lock (activeVoices)
			{
				for (int i = activeVoices.Count - 1; i >= 0; i--)
				{
					var voice = activeVoices[i];
					voice.UpdateStateFromOpenAL();
					if (voice.IsStopped)
					{
						voice.Dispose();
						activeVoices.RemoveAt(i);
					}
				}
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			Shutdown();
		}
	}
}
