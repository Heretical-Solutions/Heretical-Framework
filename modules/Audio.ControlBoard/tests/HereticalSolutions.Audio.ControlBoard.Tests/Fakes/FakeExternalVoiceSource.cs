using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard.Tests.Fakes
{
	/// <summary>Driver capability that hands out external (pushed-PCM) voice sources.</summary>
	public class FakeExternalVoiceSourceDriver : IExternalVoiceSourceDriver
	{
		public readonly List<FakeExternalVoiceSource> Created = new List<FakeExternalVoiceSource>();

		public IExternalVoiceSource CreateExternalVoiceSource(string name)
		{
			var source = new FakeExternalVoiceSource(name);
			Created.Add(source);
			return source;
		}
	}

	/// <summary>In-memory external voice source.</summary>
	public class FakeExternalVoiceSource : IExternalVoiceSource
	{
		public Guid Id { get; } = Guid.NewGuid();

		public string Name { get; set; }

		public IBuffer Buffer => null;

		public float DefaultVolume { get; set; } = 1f;

		public float DefaultPitch { get; set; } = 1f;

		public PlaybackMode DefaultPlaybackMode { get; set; } = PlaybackMode.OneShot;

		public SpatialSettings Spatial { get; set; } = new SpatialSettings { Is2D = true };

		public string[] Tags { get; set; } = Array.Empty<string>();

		public readonly List<(float[] Samples, int FrameCount, BufferFormat Format)> PushedPcm =
			new List<(float[], int, BufferFormat)>();

		public int FlushCalls { get; private set; }

		public bool IsStreaming => true;

		public FakeExternalVoiceSource(string name)
		{
			Name = name;
		}

		public IVoice Play(VoicePlaybackSettings? overrides = null) => new FakeVoice();

		public IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null) =>
			new FakeVoice { Position = position };

		public void PushPcm(float[] samples, int frameCount, BufferFormat format)
		{
			PushedPcm.Add((samples, frameCount, format));
		}

		public void Flush()
		{
			FlushCalls++;
		}

		public void Dispose()
		{
		}
	}
}