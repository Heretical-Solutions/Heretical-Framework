using System;
using System.Numerics;
using Silk.NET.OpenAL;

namespace HereticalSolutions.Audio.Drivers.OpenALSoft
{
	/// <summary>
	/// An OpenAL source playing an OpenALSoftBuffer. Transient.
	/// State is read back from the driver when queried (honest, driver-truthful).
	/// </summary>
	public class OpenALSoftVoice : IVoice
	{
		private readonly OpenALSoftDriver driver;
		private readonly OpenALSoftSource templateSource;

		private readonly uint sourceId;
		private readonly float totalDurationSeconds;

		private bool disposed = false;

		private Vector3? position = null;
		private Vector3? velocity = null;

		private float volume = 1f;
		private float pitch = 1f;

		private VoiceState cachedState = VoiceState.Playing;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public ISource Source => templateSource;

		/// <inheritdoc/>
		public bool IsPlaying => State == VoiceState.Playing;

		/// <inheritdoc/>
		public bool IsPaused => State == VoiceState.Paused;

		/// <inheritdoc/>
		public bool IsStopped => State == VoiceState.Stopped;

		/// <inheritdoc/>
		public float Volume
		{
			get => volume;
			set
			{
				volume = Math.Clamp(value, 0.0f, 1.0f);
				var al = driver.GetAl();
				if (al != null)
					al.SetSourceProperty(sourceId, SourceFloat.Gain, volume);
			}
		}

		/// <inheritdoc/>
		public float Pitch
		{
			get => pitch;
			set
			{
				pitch = Math.Max(0.01f, value);
				var al = driver.GetAl();
				if (al != null)
					al.SetSourceProperty(sourceId, SourceFloat.Pitch, pitch);
			}
		}

		/// <inheritdoc/>
		public Vector3? Position
		{
			get => position;
			set
			{
				position = value;
				var al = driver.GetAl();
				if (al != null && value.HasValue)
					al.SetSourceProperty(sourceId, SourceVector3.Position, value.Value.X, value.Value.Y, value.Value.Z);
			}
		}

		/// <inheritdoc/>
		public Vector3? Velocity
		{
			get => velocity;
			set
			{
				velocity = value;
				var al = driver.GetAl();
				if (al != null && value.HasValue)
					al.SetSourceProperty(sourceId, SourceVector3.Velocity, value.Value.X, value.Value.Y, value.Value.Z);
			}
		}

			/// <inheritdoc/>
			public float ElapsedTime
			{
				get
				{
					var al = driver.GetAl();
					if (al == null) return 0f;
					al.GetSourceProperty(sourceId, SourceFloat.SecOffset, out float seconds);
					return seconds;
				}
			}

		/// <inheritdoc/>
		public float TotalDuration => totalDurationSeconds;

		/// <inheritdoc/>
		public float NormalizedTime => totalDurationSeconds > 0f
			? Math.Clamp(ElapsedTime / totalDurationSeconds, 0f, 1f)
			: 0f;

		/// <summary>Cached state (queried on UpdateStateFromOpenAL).</summary>
		public VoiceState State => cachedState;

		internal OpenALSoftVoice(OpenALSoftDriver driver, OpenALSoftSource source)
		{
			this.driver = driver;
			templateSource = source;

			var al = driver.GetAl();
			if (al == null)
				throw new InvalidOperationException("OpenAL API not available");

			var sources = al.GenSources(1);
			sourceId = sources[0];

			totalDurationSeconds = (float)(source.Buffer?.Duration.TotalSeconds ?? 0.0);

			if (source.Buffer is OpenALSoftBuffer buf)
			{
				al.SetSourceProperty(sourceId, SourceInteger.Buffer, (int)buf.BufferId);
			}

			// Default spatialization per driver global HRTF mode
			if (driver.GlobalHRTFMode != HRTFMode.Off)
				SetSpatialization(true);

			// Honor 2D defaults
			if (source.Spatial.Is2D)
				SetSourceRelative(true);
		}

		private void SetSourceRelative(bool relative)
		{
			var al = driver.GetAl();
			if (al == null) return;
			al.SetSourceProperty(sourceId, SourceBoolean.SourceRelative, relative);
		}

		/// <summary>Binds/unbinds spatialization (AL_SOFT_source_spatialize).</summary>
		internal void SetSpatialization(bool enabled)
		{
			var al = driver.GetAl();
			if (al == null) return;

			// AL_SOURCE_SPATIALIZE_SOFT is an extension parameter, not in Silk's enums —
			// cast through SourceInteger to reach the underlying setter.
			al.SetSourceProperty(
				sourceId,
				(SourceInteger)OpenALSoftDriver.AL_SOURCE_SPATIALIZE_SOFT,
				enabled ? 1 : 0);
		}

		/// <summary>Starts playback.</summary>
		public void Play()
		{
			var al = driver.GetAl();
			if (al == null) return;

			// Apply playback mode: Looping source flag
			var mode = templateSource.DefaultPlaybackMode;
			al.SetSourceProperty(
				sourceId,
				SourceBoolean.Looping,
				mode == PlaybackMode.Loop);

			al.SourcePlay(sourceId);
			cachedState = VoiceState.Playing;
		}

		/// <summary>Applies distance model + rolloff.</summary>
		internal void SetDistanceModel(DistanceModel model, float rolloffFactor)
		{
			var al = driver.GetAl();
			if (al == null) return;

			// AL_DISTANCE_MODEL set at context/global level; per-source rolloff.
			al.SetSourceProperty(sourceId, SourceFloat.RolloffFactor, rolloffFactor);

			// AL linear/inverse/exponential mapping (global switch — see driver Update for global set)
			switch (model)
			{
				case DistanceModel.None:
					al.SetSourceProperty(sourceId, SourceFloat.RolloffFactor, 0f);
					break;
				case DistanceModel.Inverse:
				case DistanceModel.Linear:
				case DistanceModel.Exponential:
					break;
			}
		}

		/// <summary>Applies min/max distance.</summary>
		internal void SetMinMaxDistance(float minDistance, float maxDistance)
		{
			var al = driver.GetAl();
			if (al == null) return;

			al.SetSourceProperty(sourceId, SourceFloat.ReferenceDistance, Math.Max(0f, minDistance));
			al.SetSourceProperty(sourceId, SourceFloat.MaxDistance, Math.Max(0f, maxDistance));
		}

		/// <summary>Sets Doppler factor.</summary>
		internal void SetDoppler(float dopplerFactor)
		{
			var al = driver.GetAl();
			if (al == null) return;
			// DopplerFactor is a global AL attribute; we set it directly.
			al.DopplerFactor(Math.Max(0f, dopplerFactor));
		}

		/// <summary>Applies playback mode (looping) without re-playing.</summary>
		internal void SetPlaybackMode(PlaybackMode mode)
		{
			var al = driver.GetAl();
			if (al == null) return;
			al.SetSourceProperty(sourceId, SourceBoolean.Looping, mode == PlaybackMode.Loop);
		}

		/// <inheritdoc/>
		public void Pause()
		{
			var al = driver.GetAl();
			if (al == null) return;
			al.SourcePause(sourceId);
			cachedState = VoiceState.Paused;
		}

		/// <inheritdoc/>
		public void Resume()
		{
			var al = driver.GetAl();
			if (al == null) return;
			al.SourcePlay(sourceId);
			cachedState = VoiceState.Playing;
		}

		/// <inheritdoc/>
		public void Stop()
		{
			var al = driver.GetAl();
			if (al == null) return;
			al.SourceStop(sourceId);
			cachedState = VoiceState.Stopped;
		}

		/// <inheritdoc/>
		public void Stop(float fadeOutSeconds)
		{
			// OpenAL-Soft has no built-in per-source fade; treated as instant stop.
			Stop();
		}

		/// <inheritdoc/>
		public void Seek(float seconds)
		{
			var al = driver.GetAl();
			if (al == null) return;
			al.SetSourceProperty(sourceId, SourceFloat.SecOffset, Math.Max(0f, seconds));
		}

		/// <summary>Syncs cached state from the driver.</summary>
		internal void UpdateStateFromOpenAL()
		{
			var al = driver.GetAl();
			if (al == null) return;

			al.GetSourceProperty(sourceId, GetSourceInteger.SourceState, out int rawState);
			switch ((SourceState)rawState)
			{
				case SourceState.Playing: cachedState = VoiceState.Playing; break;
				case SourceState.Paused: cachedState = VoiceState.Paused; break;
				case SourceState.Stopped:
				case SourceState.Initial:
				default: cachedState = VoiceState.Stopped; break;
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (disposed) return;
			disposed = true;

			var al = driver.GetAl();
			if (al != null && sourceId != 0)
			{
				al.SourceStop(sourceId);
				uint[] ids = { sourceId };
				al.DeleteSources(ids);
			}
		}
	}
}
