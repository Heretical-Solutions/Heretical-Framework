using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.Drivers.MiniAudio.Tests.Fakes
{
	/// <summary>
	/// Foreign IBuffer implementation used to pin the driver's
	/// "buffer belongs to another driver" rejection paths.
	/// </summary>
	public class StubBuffer : IBuffer
	{
		public bool Disposed { get; private set; }

		public Guid Id { get; } = Guid.NewGuid();
		public string Name { get; } = "StubBuffer";
		public IAudioDriver Owner => null;
		public BufferFormat Format { get; } = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16, DataSize = 0 };
		public BufferState State { get; } = BufferState.Ready;
		public TimeSpan Duration => TimeSpan.Zero;
		public int DataSize => 0;
		public bool IsStreaming => false;
		public IReadOnlyList<float> Samples => Array.Empty<float>();

		public void Dispose() => Disposed = true;
	}

	/// <summary>
	/// Foreign ISource implementation used to pin the driver's
	/// "not a MiniAudio source" rejection path.
	/// </summary>
	public class StubSource : ISource
	{
		public Guid Id { get; } = Guid.NewGuid();
		public string Name { get; } = "StubSource";
		public IBuffer Buffer { get; } = new StubBuffer();
		public float DefaultVolume { get; set; } = 1f;
		public float DefaultPitch { get; set; } = 1f;
		public PlaybackMode DefaultPlaybackMode { get; set; } = PlaybackMode.OneShot;
		public SpatialSettings Spatial { get; set; } = new SpatialSettings();
		public string[] Tags { get; set; } = Array.Empty<string>();

		public IVoice Play(VoicePlaybackSettings? overrides = null) => throw new NotSupportedException();
		public IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null) => throw new NotSupportedException();
		public void Dispose() { }
	}
}