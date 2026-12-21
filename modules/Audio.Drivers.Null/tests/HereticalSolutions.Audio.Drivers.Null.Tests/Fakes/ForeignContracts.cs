using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.Drivers.Null.Tests.Fakes
{
	/// <summary>
	/// Minimal foreign buffer used to prove the driver's buffer-ownership guard
	/// without any audio backend.
	/// </summary>
	internal sealed class ForeignBuffer : IBuffer
	{
		public Guid Id { get; } = Guid.NewGuid();

		public string Name => "ForeignBuffer";

		public IAudioDriver Owner => null;

		public BufferFormat Format => new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 0 };

		public BufferState State => BufferState.Ready;

		public TimeSpan Duration => TimeSpan.Zero;

		public int DataSize => 0;

		public bool IsStreaming => false;

		public IReadOnlyList<float> Samples => Array.Empty<float>();

		public void Dispose() { }
	}

	/// <summary>
	/// Minimal foreign voice used to prove the spatial setters ignore voices that
	/// do not belong to the null driver.
	/// </summary>
	internal sealed class ForeignVoice : IVoice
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