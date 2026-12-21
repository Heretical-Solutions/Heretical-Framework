using System;
using System.Numerics;
using SteamAudio;

namespace HereticalSolutions.Audio.Drivers.SteamAudio
{
	/// <summary>
	/// Steam Audio voice — owns a phonon DirectEffect + BinauralEffect pair and
	/// renders the source's mono PCM one frame at a time.
	/// </summary>
	public unsafe class SteamAudioVoice : IVoice
	{
		private readonly SteamAudioDriver driver;
		private readonly SteamAudioSource templateSource;

		private IPL.DirectEffect directEffect;
		private IPL.BinauralEffect binauralEffect;

		private bool effectsCreated = false;
		private bool disposed = false;

		private int pcmCursor = 0;

		private Vector3? position = null;
		private Vector3? velocity = null;
		private float volume = 1f;
		private float pitch = 1f;
		private bool hrtfEnabled = true;

		private PlaybackMode playbackMode = PlaybackMode.OneShot;
		private DistanceModel distanceModel = DistanceModel.Inverse;
		private float rolloffFactor = 1f;
		private float minDistance = 1f;
		private float maxDistance = 1000f;
		private float dopplerFactor = 1f;

		private VoiceState state = VoiceState.Stopped;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public ISource Source => templateSource;

		/// <inheritdoc/>
		public bool IsPlaying => state == VoiceState.Playing;

		/// <inheritdoc/>
		public bool IsPaused => state == VoiceState.Paused;

		/// <inheritdoc/>
		public bool IsStopped => state == VoiceState.Stopped;

		/// <inheritdoc/>
		public VoiceState State => state;

		/// <inheritdoc/>
		public float Volume { get => volume; set => volume = Math.Clamp(value, 0f, 1f); }

		/// <inheritdoc/>
		public float Pitch { get => pitch; set => pitch = Math.Max(0.01f, value); }

		/// <inheritdoc/>
		public Vector3? Position { get => position; set => position = value; }

		/// <inheritdoc/>
		public Vector3? Velocity { get => velocity; set => velocity = value; }

		/// <inheritdoc/>
		public float ElapsedTime => pitch > 0f ? (pcmCursor / 44100f) / pitch : 0f;

		/// <inheritdoc/>
		public float TotalDuration => (float)(templateSource.Buffer?.Duration.TotalSeconds ?? 0.0);

		/// <inheritdoc/>
		public float NormalizedTime
		{
			get
			{
				float total = TotalDuration;
				return total > 0f ? Math.Clamp(ElapsedTime / total, 0f, 1f) : 0f;
			}
		}

		internal SteamAudioVoice(SteamAudioDriver driver, SteamAudioSource source)
		{
			this.driver = driver;
			templateSource = source;

			CreateEffects();
		}

		private void CreateEffects()
		{
			var audioSettings = driver.AudioSettings;

			var directSettings = new IPL.DirectEffectSettings { NumChannels = 1 };
			var errD = IPL.DirectEffectCreate(
				driver.Context, in audioSettings, in directSettings, out directEffect);

			var binauralSettings = new IPL.BinauralEffectSettings { Hrtf = driver.Hrtf };
			var errB = IPL.BinauralEffectCreate(
				driver.Context, in audioSettings, in binauralSettings, out binauralEffect);

			if (errD != IPL.Error.Success || errB != IPL.Error.Success)
				throw new Audio.Core.AudioException(
					Audio.Core.AudioErrorCode.NativeCallFailed,
					$"SteamAudio effect creation failed (direct={errD}, binaural={errB})");

			effectsCreated = true;
		}

		/// <summary>Starts playback.</summary>
		public void Play()
		{
			if (disposed || !effectsCreated) return;
			state = VoiceState.Playing;
		}

		/// <inheritdoc/>
		public void Pause() { if (state == VoiceState.Playing) state = VoiceState.Paused; }

		/// <inheritdoc/>
		public void Resume() { if (state == VoiceState.Paused) state = VoiceState.Playing; }

		/// <inheritdoc/>
		public void Stop()
		{
			state = VoiceState.Stopped;
			pcmCursor = 0;
		}

		/// <inheritdoc/>
		public void Stop(float fadeOutSeconds) => Stop();

		/// <inheritdoc/>
		public void Seek(float seconds)
		{
			float total = TotalDuration;
			int frame = (int)(Math.Clamp(seconds, 0f, total > 0f ? total : seconds) * 44100f);
			pcmCursor = frame;
			if (state == VoiceState.Stopped) state = VoiceState.Playing;
		}

		/// <summary>Applies playback mode.</summary>
		internal void SetPlaybackMode(PlaybackMode mode) => playbackMode = mode;

		/// <summary>Applies distance model.</summary>
		internal void SetDistanceModel(DistanceModel model, float rolloff)
		{
			distanceModel = model;
			rolloffFactor = rolloff;
		}

		/// <summary>Applies min/max distance.</summary>
		internal void SetMinMaxDistance(float minDistance, float maxDistance)
		{
			this.minDistance = minDistance;
			this.maxDistance = maxDistance;
		}

		/// <summary>Applies Doppler factor (kept for when phonon Doppler is wired).</summary>
		internal void SetDoppler(float dopplerFactor) => this.dopplerFactor = dopplerFactor;

		/// <summary>Enables/disables HRTF binaural path.</summary>
		internal void SetHrtfEnabled(bool enabled) => hrtfEnabled = enabled;

		/// <summary>
		/// Renders one frame of this voice into the driver's scratch buffers:
		/// monoIn (source PCM) → directOut (distance attenuation) → binauralOut (HRTF stereo).
		/// </summary>
		internal void ProcessFrame(
			IPL.AudioBuffer monoIn,
			IPL.AudioBuffer directOut,
			IPL.AudioBuffer binauralOut)
		{
			if (state != VoiceState.Playing) return;

			var buffer = templateSource.Buffer as SteamAudioBuffer;
			if (buffer == null || buffer.MonoPcm.Length == 0) return;

			var pcm = buffer.MonoPcm;
			int frame = driver.FrameSize;
			float* mono = ((float**)monoIn.Data)[0];

			// Fill mono input with current frame of source PCM.
			int written = 0;
			for (int i = 0; i < frame; i++)
			{
				if (pcmCursor >= pcm.Length)
				{
					if (playbackMode == PlaybackMode.Loop)
						pcmCursor = 0;
					else
					{
						for (; i < frame; i++) mono[i] = 0f;
						state = VoiceState.Stopped;
						break;
					}
				}
				mono[i] = pcm[pcmCursor] * volume;
				pcmCursor++;
				written++;
			}
			if (written == 0) return;

			// Distance attenuation via phonon
			var srcPos = position ?? Vector3.Zero;
			var listenerPos = driver.ListenerPosition;
			float dist = Vector3.Distance(srcPos, listenerPos);

			var model = new IPL.DistanceAttenuationModel
			{
				Type = distanceModel == DistanceModel.Inverse
					? IPL.DistanceAttenuationModelType.InverseDistance
					: IPL.DistanceAttenuationModelType.Default,
				MinDistance = minDistance
			};

			float attenuation = IPL.DistanceAttenuationCalculate(
				driver.Context,
				ToIPL(srcPos),
				ToIPL(listenerPos),
				in model);

			var directParams = new IPL.DirectEffectParams
			{
				Flags = IPL.DirectEffectFlags.ApplyDistanceAttenuation,
				DistanceAttenuation = attenuation
			};

			IPL.DirectEffectApply(directEffect, ref directParams, ref monoIn, ref directOut);

			// HRTF binaural render (mono → stereo)
			if (hrtfEnabled && driver.GlobalHRTFMode != HRTFMode.Off)
			{
				var dir = Vector3.Normalize(srcPos - listenerPos);
				if (float.IsNaN(dir.X)) dir = Vector3.UnitZ;

				var binParams = new IPL.BinauralEffectParams
				{
					Direction = ToIPL(dir),
					Interpolation = IPL.HrtfInterpolation.Bilinear,
					SpatialBlend = 1.0f,
					Hrtf = driver.Hrtf,
					PeakDelays = IntPtr.Zero
				};
				IPL.BinauralEffectApply(binauralEffect, ref binParams, ref directOut, ref binauralOut);
			}
			else
			{
				// Mono→stereo upmix when HRTF is off: copy direct into both channels.
				float* direct = ((float**)directOut.Data)[0];
				float* outL = ((float**)binauralOut.Data)[0];
				float* outR = ((float**)binauralOut.Data)[1];
				for (int i = 0; i < frame; i++)
				{
					outL[i] = direct[i];
					outR[i] = direct[i];
				}
			}
		}

		/// <summary>State sync is managed inline by ProcessFrame.</summary>
		internal void SyncPlaybackState()
		{
			// State transitions occur in ProcessFrame; nothing extra to do here.
		}

		private static IPL.Vector3 ToIPL(Vector3 v) => new IPL.Vector3 { X = v.X, Y = v.Y, Z = v.Z };

		/// <inheritdoc/>
		public void Dispose()
		{
			if (disposed) return;
			disposed = true;

			if (effectsCreated)
			{
				if (directEffect.Handle != IntPtr.Zero)
				{
					IPL.DirectEffectRelease(ref directEffect);
					directEffect = default;
				}
				if (binauralEffect.Handle != IntPtr.Zero)
				{
					IPL.BinauralEffectRelease(ref binauralEffect);
					binauralEffect = default;
				}
			}
		}
	}
}
