using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen.Tests.Fakes
{
	/// <summary>
	/// Minimal foreign buffer used to prove driver buffer/source ownership guards
	/// without a native audio backend.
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
	/// Minimal foreign source used to prove driver play/source-type guards
	/// without a native audio backend.
	/// </summary>
	internal sealed class ForeignSource : ISource
	{
		public Guid Id { get; } = Guid.NewGuid();

		public string Name => "ForeignSource";

		public IBuffer Buffer => new ForeignBuffer();

		public float DefaultVolume { get; set; } = 1f;

		public float DefaultPitch { get; set; } = 1f;

		public PlaybackMode DefaultPlaybackMode { get; set; } = PlaybackMode.OneShot;

		public SpatialSettings Spatial { get; set; } = new SpatialSettings();

		public string[] Tags { get; set; } = Array.Empty<string>();

		public IVoice Play(VoicePlaybackSettings? overrides = null) => null;

		public IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null) => null;

		public void Dispose() { }
	}

	/// <summary>
	/// Minimal foreign voice used to prove driver spatial/HRTF voice-type guards
	/// without a native audio backend.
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