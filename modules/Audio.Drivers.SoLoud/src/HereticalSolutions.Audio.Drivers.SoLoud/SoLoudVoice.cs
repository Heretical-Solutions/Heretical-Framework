using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.SoLoud
{
	/// <summary>
	/// SoLoud voice — wraps a SoLoud voice handle (uint) returned by play()/play3d().
	/// State is synced from the native backend (isValidVoiceHandle / getPause).
	/// </summary>
	public class SoLoudVoice : IVoice
	{
		private readonly SoLoudDriver driver;
		private readonly SoLoudSource templateSource;

		private uint handle = 0;
		private bool handleValid = false;
		private bool disposed = false;

		private Vector3? position = null;
		private Vector3? velocity = null;
		private float volume = 1f;
		private float pitch = 1f;
		private VoiceState cachedState = VoiceState.Stopped;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public ISource Source => templateSource;

		/// <inheritdoc/>
		public bool IsPlaying => cachedState == VoiceState.Playing;

		/// <inheritdoc/>
		public bool IsPaused => cachedState == VoiceState.Paused;

		/// <inheritdoc/>
		public bool IsStopped => cachedState == VoiceState.Stopped;

		/// <inheritdoc/>
		public VoiceState State => cachedState;

		/// <inheritdoc/>
		public float Volume
		{
			get => volume;
			set
			{
				volume = Math.Clamp(value, 0f, 1f);
				if (handleValid)
					driver.GetSoloud().setVolume(handle, volume);
			}
		}

		/// <inheritdoc/>
		public float Pitch
		{
			get => pitch;
			set
			{
				pitch = Math.Max(0.01f, value);
				if (handleValid)
					driver.GetSoloud().setRelativePlaySpeed(handle, pitch);
			}
		}

		/// <inheritdoc/>
		public Vector3? Position
		{
			get => position;
			set
			{
				position = value;
				if (handleValid && value.HasValue)
					driver.GetSoloud().set3dSourcePosition(handle, value.Value.X, value.Value.Y, value.Value.Z);
			}
		}

		/// <inheritdoc/>
		public Vector3? Velocity
		{
			get => velocity;
			set
			{
				velocity = value;
				if (handleValid && value.HasValue)
					driver.GetSoloud().set3dSourceVelocity(handle, value.Value.X, value.Value.Y, value.Value.Z);
			}
		}

		/// <inheritdoc/>
		public float ElapsedTime
		{
			get
			{
				if (!handleValid) return 0f;
				return (float)Math.Max(0.0, driver.GetSoloud().getStreamTime(handle));
			}
		}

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

		internal SoLoudVoice(SoLoudDriver driver, SoLoudSource source)
		{
			this.driver = driver;
			templateSource = source;
		}

		/// <summary>Starts playback (2D or 3D depending on source spatial settings).</summary>
		public void Play()
		{
			if (disposed) return;

			var sl = driver.GetSoloud();
			var buffer = templateSource.Buffer as SoLoudBuffer;
			if (buffer == null)
				throw new InvalidOperationException("Source has no SoLoud buffer");

			global::SoLoud.SoloudObject sample = buffer.Stream != null
				? (global::SoLoud.SoloudObject)buffer.Stream
				: (global::SoLoud.SoloudObject)buffer.Wav;

			if (sample == null)
				throw new InvalidOperationException("SoLoud buffer has no playable audio source");

			bool spatial = !templateSource.Spatial.Is2D;

			if (spatial)
			{
				var pos = position ?? Vector3.Zero;
				handle = sl.play3d(sample, pos.X, pos.Y, pos.Z, 0f, 0f, 0f, volume, 1 /* paused */, 0);
			}
			else
			{
				handle = sl.play(sample, volume, 0f, 1 /* paused */, 0);
			}

			handleValid = sl.isValidVoiceHandle(handle) != 0;
			if (!handleValid)
				throw new Audio.Core.AudioException(
					Audio.Core.AudioErrorCode.NativeCallFailed,
					$"SoLoud play failed: {sl.getErrorString((int)handle)}");

			// Loop flag is per-voice in SoLoud.
			sl.setLooping(handle, templateSource.DefaultPlaybackMode == PlaybackMode.Loop ? 1 : 0);

			if (pitch != 1f)
				sl.setRelativePlaySpeed(handle, pitch);

			if (spatial)
				ApplySpatialSettings();

			sl.setPause(handle, 0);
			cachedState = VoiceState.Playing;
		}

		private void ApplySpatialSettings()
		{
			var sl = driver.GetSoloud();
			var s = templateSource.Spatial;
			sl.set3dSourceMinMaxDistance(handle, s.MinDistance, s.MaxDistance);
			sl.set3dSourceAttenuation(handle, ToSoLoudModel(s.DistanceModel), s.RolloffFactor);
			sl.set3dSourceDopplerFactor(handle, s.DopplerFactor);
		}

		private static uint ToSoLoudModel(DistanceModel model) => model switch
		{
			DistanceModel.None => 0u,          // NO_DISTANCE
			DistanceModel.Inverse => 1u,       // INVERSE_DISTANCE
			DistanceModel.Linear => 2u,        // LINEAR_DISTANCE
			DistanceModel.Exponential => 3u,   // EXPONENTIAL_DISTANCE
			_ => 1u
		};

		/// <summary>Applies distance model + rolloff live.</summary>
		internal void SetDistanceModel(DistanceModel model, float rolloffFactor)
		{
			if (!handleValid) return;
			driver.GetSoloud().set3dSourceAttenuation(handle, ToSoLoudModel(model), rolloffFactor);
		}

		/// <summary>Applies min/max distance live.</summary>
		internal void SetMinMaxDistance(float minDistance, float maxDistance)
		{
			if (!handleValid) return;
			driver.GetSoloud().set3dSourceMinMaxDistance(handle, minDistance, maxDistance);
		}

		/// <summary>Applies per-source Doppler factor live.</summary>
		internal void SetDoppler(float dopplerFactor)
		{
			if (!handleValid) return;
			driver.GetSoloud().set3dSourceDopplerFactor(handle, dopplerFactor);
		}

		/// <summary>Applies playback mode (looping) live.</summary>
		internal void SetPlaybackMode(PlaybackMode mode)
		{
			if (!handleValid) return;
			driver.GetSoloud().setLooping(handle, mode == PlaybackMode.Loop ? 1 : 0);
		}

		/// <inheritdoc/>
		public void Pause()
		{
			if (!handleValid) return;
			driver.GetSoloud().setPause(handle, 1);
			cachedState = VoiceState.Paused;
		}

		/// <inheritdoc/>
		public void Resume()
		{
			if (!handleValid) return;
			driver.GetSoloud().setPause(handle, 0);
			cachedState = VoiceState.Playing;
		}

		/// <inheritdoc/>
		public void Stop()
		{
			if (!handleValid) return;
			driver.GetSoloud().stop(handle);
			cachedState = VoiceState.Stopped;
		}

		/// <inheritdoc/>
		public void Stop(float fadeOutSeconds)
		{
			if (fadeOutSeconds <= 0f)
			{
				Stop();
				return;
			}

			var sl = driver.GetSoloud();
			sl.fadeVolume(handle, 0f, fadeOutSeconds);
			sl.scheduleStop(handle, fadeOutSeconds);
			cachedState = VoiceState.Stopped; // intent; SyncState confirms once native side drains
		}

		/// <inheritdoc/>
		public void Seek(float seconds)
		{
			if (!handleValid) return;
			driver.GetSoloud().seek(handle, Math.Max(0.0, (double)seconds));
		}

		/// <summary>Syncs cached state from the native handle.</summary>
		internal void SyncState()
		{
			if (!handleValid)
			{
				cachedState = VoiceState.Stopped;
				return;
			}

			var sl = driver.GetSoloud();
			if (sl.isValidVoiceHandle(handle) == 0)
			{
				cachedState = VoiceState.Stopped;
				handleValid = false;
				return;
			}

			cachedState = sl.getPause(handle) != 0 ? VoiceState.Paused : VoiceState.Playing;
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (disposed) return;
			disposed = true;
			if (handleValid && driver.IsInitialized)
			{
				try { driver.GetSoloud().stop(handle); } catch { }
			}
			handleValid = false;
		}
	}
}
