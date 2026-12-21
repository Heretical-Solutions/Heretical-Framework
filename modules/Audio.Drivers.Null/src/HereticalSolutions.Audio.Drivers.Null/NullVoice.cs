using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.Null
{
	/// <summary>
	/// Null voice implementation for tests.
	/// Simulates playback state and timing honestly.
	/// </summary>
	public class NullVoice : IVoice
	{
		private bool disposed = false;
		private PlaybackMode playbackMode = PlaybackMode.OneShot;
		private float durationSeconds;
		private VoiceState state = VoiceState.Playing;
		private float elapsedTime = 0f;

		/// <summary>Total length of the underlying buffer in seconds.</summary>
		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public ISource Source { get; }

		/// <inheritdoc/>
		public bool IsPlaying => State == VoiceState.Playing;

		/// <inheritdoc/>
		public bool IsPaused => State == VoiceState.Paused;

		/// <inheritdoc/>
		public bool IsStopped => State == VoiceState.Stopped;

		/// <inheritdoc/>
		public float Volume { get; set; } = 1.0f;

		/// <inheritdoc/>
		public float Pitch { get; set; } = 1.0f;

		/// <inheritdoc/>
		public Vector3? Position { get; set; }

		/// <inheritdoc/>
		public Vector3? Velocity { get; set; }

		/// <inheritdoc/>
		public float ElapsedTime => elapsedTime;

		/// <inheritdoc/>
		public float TotalDuration => durationSeconds;

		/// <inheritdoc/>
		public float NormalizedTime => durationSeconds > 0f ? Math.Clamp(elapsedTime / durationSeconds, 0f, 1f) : 0f;

		/// <summary>When true, the owning driver removes this voice from its active list on Stop.</summary>
		internal bool AutoRemove { get; set; } = true;

		/// <summary>
		/// Creates a new null voice for a source.
		/// </summary>
		public NullVoice(ISource source)
		{
			Source = source;
			playbackMode = source?.DefaultPlaybackMode ?? PlaybackMode.OneShot;
			durationSeconds = (float)(source?.Buffer?.Duration.TotalSeconds ?? 0.0);
			State = VoiceState.Playing;
		}

		/// <summary>
		/// Advances simulated playback.
		/// </summary>
		internal void SimulateUpdate(float deltaTime)
		{
			if (State != VoiceState.Playing)
				return;

			elapsedTime += deltaTime;

			if (durationSeconds <= 0f)
			{
				// Streaming / unbounded source (e.g., external voice source) — runs until stopped.
				return;
			}

			if (playbackMode == PlaybackMode.Loop || playbackMode == PlaybackMode.PingPong)
			{
				while (elapsedTime >= durationSeconds && durationSeconds > 0f)
					elapsedTime -= durationSeconds;
			}
			else
			{
				if (elapsedTime >= durationSeconds)
				{
					elapsedTime = durationSeconds;
					State = VoiceState.Stopped;
				}
			}
		}

		/// <inheritdoc/>
		public void Pause()
		{
			if (State == VoiceState.Playing)
				State = VoiceState.Paused;
		}

		/// <inheritdoc/>
		public void Resume()
		{
			if (State == VoiceState.Paused)
				State = VoiceState.Playing;
		}

		/// <inheritdoc/>
		public void Stop()
		{
			if (disposed) return;
			State = VoiceState.Stopped;
		}

		/// <inheritdoc/>
		public void Stop(float fadeOutSeconds)
		{
			// Fade ignored for null driver; treated as instant stop.
			if (disposed) return;
			State = VoiceState.Stopped;
		}

		/// <inheritdoc/>
		public void Seek(float seconds)
		{
			elapsedTime = Math.Clamp(seconds, 0f, durationSeconds > 0f ? durationSeconds : seconds);
			if (State == VoiceState.Stopped)
				State = VoiceState.Playing;
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			disposed = true;
		}

		/// <inheritdoc/>
		public VoiceState State
		{
			get => state;
			internal set => state = value;
		}
	}
}
