using System;
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Drivers.MiniAudio;
using HereticalSolutions.Logging;

namespace HereticalSolutions.SpatialAudio.MiniAudio
{
	/// <summary>
	/// miniaudio spatial audio backend driver — the non-Unity spatial backend
	/// counterpart of the Unity spatial audio adapter. Composes the existing
	/// Audio.Drivers.MiniAudio driver (its native engine, buffers, sources,
	/// voices, and listener) and layers the spatialization surface the base
	/// driver does not implement: <see cref="ISpatialAudioDriver"/> with
	/// 3D source position/velocity/attenuation/min-max-distance/doppler and
	/// engine-listener pose routing (position, direction, up, velocity).
	///
	/// Spatialization is miniaudio's OpenAL-equivalent model: distance
	/// attenuation (none/inverse/linear/exponential), stereo panning derived
	/// from the listener/source geometry, cones, and the Doppler effect. HRTF
	/// and environmental occlusion are not supported by the consumed native
	/// library and are not advertised.
	///
	/// All playback routing delegates to the wrapped base driver; this driver
	/// is the spatial-capable peer that satisfies the contracts the
	/// SpatialAudio façade consumes. When the native miniaudio library is not
	/// loadable, initialization reports not-initialized (never a fake
	/// success), matching the base driver's probe behavior.
	/// </summary>
	public class SpatialAudioMiniAudioDriver : IAudioDriver, ISpatialAudioDriver
	{
		private const float DefaultSpeedOfSound = 343.3f;

		private readonly MiniAudioDriver baseDriver;
		private readonly ILogger logger;
		private float speedOfSound = DefaultSpeedOfSound;

		/// <inheritdoc/>
		public AudioDriverInfo Info { get; } = new AudioDriverInfo
		{
			Name = "MiniAudio Spatial",
			Description = "miniaudio spatial audio backend (3D sources, listener pose, attenuation + panning)",
			SupportedPlatforms = new[] { "Windows", "macOS", "Linux", "Android", "iOS", "WebGL" },
			IsBundled = true
		};

		/// <inheritdoc/>
		public AudioDriverCapabilities Capabilities =>
			AudioDriverCapabilities.Playback | AudioDriverCapabilities.Spatial;

		/// <inheritdoc/>
		public bool IsInitialized => baseDriver.IsInitialized;

		/// <summary>The wrapped base driver owning the native engine and playback resources.</summary>
		public MiniAudioDriver BaseDriver => baseDriver;

		/// <summary>Parameterless ctor for catalog discovery.</summary>
		public SpatialAudioMiniAudioDriver()
			: this(null)
		{
		}

		/// <summary>Ctor with framework logger.</summary>
		public SpatialAudioMiniAudioDriver(ILogger logger)
		{
			this.logger = logger;
			baseDriver = new MiniAudioDriver(logger);
		}

		/// <inheritdoc/>
		public bool Initialize(AudioSettings settings)
		{
			if (IsInitialized)
				return true;

			bool initialized = baseDriver.Initialize(settings);
			if (!initialized)
			{
				logger?.LogWarning("MiniAudio spatial backend: native library not loadable or engine init failed — driver inactive. Deploy libminiaudio (miniaudio.dll / libminiaudio.so / libminiaudio.dylib) where the host loads it.");
			}
			else
			{
				logger?.Log("MiniAudio spatial backend initialized");
			}
			return initialized;
		}

		/// <inheritdoc/>
		public void Shutdown() =>
			baseDriver.Shutdown();

		/// <inheritdoc/>
		public TCapability GetCapability<TCapability>() where TCapability : class
		{
			if (typeof(TCapability).IsAssignableFrom(GetType()))
				return this as TCapability;
			return null;
		}

		/// <inheritdoc/>
		public System.Collections.Generic.IReadOnlyList<AudioDeviceInfo> EnumerateDevices() =>
			baseDriver.EnumerateDevices();

		/// <inheritdoc/>
		public IBuffer CreateBuffer(byte[] audioData, BufferFormat format, string name = null) =>
			baseDriver.CreateBuffer(audioData, format, name);

		/// <inheritdoc/>
		public IBuffer CreateBufferFromFile(string filePath, string name = null) =>
			baseDriver.CreateBufferFromFile(filePath, name);

		/// <inheritdoc/>
		public IBuffer CreateStreamingBuffer(string filePath, string name = null) =>
			baseDriver.CreateStreamingBuffer(filePath, name);

		/// <inheritdoc/>
		public void DestroyBuffer(IBuffer buffer) =>
			baseDriver.DestroyBuffer(buffer);

		/// <inheritdoc/>
		public ISource CreateSource(IBuffer buffer, string name = null) =>
			baseDriver.CreateSource(buffer, name);

		/// <inheritdoc/>
		public IVoice Play(ISource source, VoicePlaybackSettings? overrides = null) =>
			baseDriver.Play(source, overrides);

		/// <inheritdoc/>
		public IVoice PlayAt(ISource source, Vector3 position, VoicePlaybackSettings? overrides = null) =>
			baseDriver.PlayAt(source, position, overrides);

		/// <inheritdoc/>
		public IListener CreateListener() =>
			baseDriver.CreateListener();

		/// <inheritdoc/>
		public IListener CreateListener(Vector3 position, Vector3 forward, Vector3 up) =>
			baseDriver.CreateListener(position, forward, up);

		/// <inheritdoc/>
		public float GlobalVolume
		{
			get => baseDriver.GlobalVolume;
			set => baseDriver.GlobalVolume = value;
		}

		/// <inheritdoc/>
		public int ActiveVoiceCount => baseDriver.ActiveVoiceCount;

		/// <inheritdoc/>
		public int MaxVoiceCount => baseDriver.MaxVoiceCount;

		/// <inheritdoc/>
		public void Update(float deltaTime) =>
			baseDriver.Update(deltaTime);

		// ──────────────────────────── ISpatialAudioDriver ────────────────────────────

		/// <inheritdoc/>
		public float SpeedOfSound
		{
			get => speedOfSound;
			set => speedOfSound = value > 0.01f ? value : DefaultSpeedOfSound;
		}

		/// <inheritdoc/>
		public void Set3DSourcePosition(IVoice voice, Vector3 position)
		{
			if (voice is MiniAudioVoice miniAudioVoice)
				miniAudioVoice.Position = position;
		}

		/// <inheritdoc/>
		public void Set3DSourceVelocity(IVoice voice, Vector3 velocity)
		{
			if (voice is MiniAudioVoice miniAudioVoice)
				miniAudioVoice.Velocity = velocity;
		}

		/// <inheritdoc/>
		public void Set3DListenerPose(IListener listener)
		{
			if (listener is MiniAudioListener miniAudioListener)
				miniAudioListener.Apply();
		}

		/// <inheritdoc/>
		public void Set3DSourceAttenuation(IVoice voice, DistanceModel model, float rolloffFactor)
		{
			if (voice is not MiniAudioVoice miniAudioVoice || !IsInitialized)
				return;

			unsafe
			{
				var soundPtr = (void*)miniAudioVoice.SoundPtr;
				if (soundPtr == null)
					return;

				MiniAudioSpatialNative.ma_sound_set_attenuation_model(soundPtr, MapDistanceModel(model));
				MiniAudioSpatialNative.ma_sound_set_rolloff(soundPtr, rolloffFactor);
			}
		}

		/// <inheritdoc/>
		public void Set3DSourceMinMaxDistance(IVoice voice, float minDistance, float maxDistance)
		{
			if (voice is not MiniAudioVoice miniAudioVoice || !IsInitialized)
				return;

			unsafe
			{
				var soundPtr = (void*)miniAudioVoice.SoundPtr;
				if (soundPtr == null)
					return;

				MiniAudioSpatialNative.ma_sound_set_min_distance(soundPtr, minDistance);
				MiniAudioSpatialNative.ma_sound_set_max_distance(soundPtr, maxDistance);
			}
		}

		/// <inheritdoc/>
		public void Set3DSourceDoppler(IVoice voice, float dopplerFactor)
		{
			if (voice is not MiniAudioVoice miniAudioVoice || !IsInitialized)
				return;

			unsafe
			{
				var soundPtr = (void*)miniAudioVoice.SoundPtr;
				if (soundPtr == null)
					return;

				MiniAudioSpatialNative.ma_sound_set_doppler_factor(soundPtr, dopplerFactor);
			}
		}

		private static int MapDistanceModel(DistanceModel model) => model switch
		{
			DistanceModel.None => 0,
			DistanceModel.Inverse => 1,
			DistanceModel.Linear => 2,
			DistanceModel.Exponential => 3,
			_ => 1
		};

		/// <inheritdoc/>
		public void Dispose() => Shutdown();
	}
}