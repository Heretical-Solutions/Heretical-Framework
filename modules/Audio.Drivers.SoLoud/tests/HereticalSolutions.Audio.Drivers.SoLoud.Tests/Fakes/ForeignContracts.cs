using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.Drivers.SoLoud.Tests.Fakes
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
}