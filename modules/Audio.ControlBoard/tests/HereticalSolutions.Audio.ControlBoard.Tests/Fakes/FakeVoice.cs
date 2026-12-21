using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard.Tests.Fakes
{
	/// <summary>Controllable in-memory voice.</summary>
	public class FakeVoice : IVoice
	{
		public Guid Id { get; } = Guid.NewGuid();

		public ISource Source { get; set; }

		public VoiceState State { get; set; } = VoiceState.Playing;

		public float Volume { get; set; } = 1f;

		public float Pitch { get; set; } = 1f;

		public Vector3? Position { get; set; }

		public Vector3? Velocity { get; set; }

		public float ElapsedTime { get; set; }

		public float TotalDuration { get; set; } = 1f;

		public bool IsPlaying => State == VoiceState.Playing;

		public bool IsPaused => State == VoiceState.Paused;

		public bool IsStopped => State == VoiceState.Stopped;

		public float NormalizedTime =>
			TotalDuration > 0f ? Math.Clamp(ElapsedTime / TotalDuration, 0f, 1f) : 0f;

		public void Pause() => State = VoiceState.Paused;

		public void Resume() => State = VoiceState.Playing;

		public void Stop() => State = VoiceState.Stopped;

		public void Stop(float fadeOutSeconds) => State = VoiceState.Stopped;

		public void Seek(float seconds) => ElapsedTime = seconds;

		public void Dispose()
		{
		}
	}
}