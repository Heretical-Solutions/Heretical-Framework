using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard.Tests.Fakes
{
	/// <summary>Controllable in-memory source that records playback calls.</summary>
	public class FakeSource : ISource
	{
		public Guid Id { get; } = Guid.NewGuid();

		public string Name { get; set; } = "FakeSource";

		public IBuffer Buffer { get; set; }

		public float DefaultVolume { get; set; } = 1f;

		public float DefaultPitch { get; set; } = 1f;

		public PlaybackMode DefaultPlaybackMode { get; set; } = PlaybackMode.OneShot;

		public SpatialSettings Spatial { get; set; } = new SpatialSettings { Is2D = true };

		public string[] Tags { get; set; } = Array.Empty<string>();

		public readonly List<VoicePlaybackSettings?> PlayCalls = new List<VoicePlaybackSettings?>();

		public readonly List<(Vector3 Position, VoicePlaybackSettings? Overrides)> PlayAtCalls =
			new List<(Vector3, VoicePlaybackSettings?)>();

		public readonly List<FakeVoice> CreatedVoices = new List<FakeVoice>();

		public IVoice Play(VoicePlaybackSettings? overrides = null)
		{
			PlayCalls.Add(overrides);
			var voice = new FakeVoice { Source = this };
			if (overrides.HasValue)
			{
				voice.Volume = overrides.Value.Volume;
				voice.Pitch = overrides.Value.Pitch;
			}
			CreatedVoices.Add(voice);
			return voice;
		}

		public IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null)
		{
			PlayAtCalls.Add((position, overrides));
			var voice = new FakeVoice { Source = this, Position = position };
			if (overrides.HasValue)
			{
				voice.Volume = overrides.Value.Volume;
				voice.Pitch = overrides.Value.Pitch;
			}
			CreatedVoices.Add(voice);
			return voice;
		}

		public void Dispose()
		{
		}
	}
}