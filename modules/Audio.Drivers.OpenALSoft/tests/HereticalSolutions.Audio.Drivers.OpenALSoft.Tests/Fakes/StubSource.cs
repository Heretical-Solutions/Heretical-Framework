using System;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.Drivers.OpenALSoft.Tests.Fakes
{
	/// <summary>
	/// Foreign ISource stand-in (not an OpenALSoftSource) for the driver's
	/// Play argument-guard tests.
	/// </summary>
	public class StubSource : ISource
	{
		public Guid Id { get; } = Guid.NewGuid();

		public string Name { get; set; } = "StubSource";

		public IBuffer Buffer { get; set; }

		public float DefaultVolume { get; set; } = 1f;

		public float DefaultPitch { get; set; } = 1f;

		public PlaybackMode DefaultPlaybackMode { get; set; } = PlaybackMode.OneShot;

		public SpatialSettings Spatial { get; set; }

		public string[] Tags { get; set; } = Array.Empty<string>();

		public IVoice Play(VoicePlaybackSettings? overrides = null) => throw new NotSupportedException();

		public IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null) => throw new NotSupportedException();

		public void Dispose() { }
	}
}