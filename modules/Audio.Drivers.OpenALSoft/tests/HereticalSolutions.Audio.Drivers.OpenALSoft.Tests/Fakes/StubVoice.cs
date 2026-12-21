using System;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.Drivers.OpenALSoft.Tests.Fakes
{
	/// <summary>
	/// IVoice stand-in for the driver's HRTF no-op guard tests (the guard
	/// returns before any voice interaction while the driver is uninitialized).
	/// </summary>
	public class StubVoice : IVoice
	{
		public Guid Id { get; } = Guid.NewGuid();

		public ISource Source => null;

		public VoiceState State => VoiceState.Stopped;

		public bool IsPlaying => false;

		public bool IsPaused => false;

		public bool IsStopped => true;

		public float Volume { get; set; } = 1f;

		public float Pitch { get; set; } = 1f;

		public Vector3? Position { get; set; }

		public Vector3? Velocity { get; set; }

		public float ElapsedTime => 0f;

		public float TotalDuration => 0f;

		public float NormalizedTime => 0f;

		public void Pause() { }

		public void Resume() { }

		public void Stop() { }

		public void Stop(float fadeOutSeconds) { }

		public void Seek(float seconds) { }

		public void Dispose() { }
	}
}