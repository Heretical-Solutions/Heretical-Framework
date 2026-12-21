using System;
using System.Numerics;

namespace HereticalSolutions.Audio
{
	/// <summary>
	/// Core source interface. Represents a persistent audio emitter template.
	/// </summary>
	public interface ISource : IDisposable
	{
		/// <summary>Unique identifier for this source.</summary>
		Guid Id { get; }

		/// <summary>Name of the source.</summary>
		string Name { get; }

		/// <summary>The buffer this source uses.</summary>
		IBuffer Buffer { get; }

		/// <summary>Default volume (0..1).</summary>
		float DefaultVolume { get; set; }

		/// <summary>Default pitch multiplier.</summary>
		float DefaultPitch { get; set; }

		/// <summary>Default playback mode.</summary>
		PlaybackMode DefaultPlaybackMode { get; set; }

		/// <summary>Spatial settings for 3D sources.</summary>
		SpatialSettings Spatial { get; set; }

		/// <summary>Tags for routing and effect scoping.</summary>
		string[] Tags { get; set; }

		/// <summary>Plays the source as a default (no position).</summary>
		IVoice Play(VoicePlaybackSettings? overrides = null);

		/// <summary>Plays the source at a specific 3D position.</summary>
		IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null);
	}

	/// <summary>
	/// Spatial settings structure.
	/// </summary>
	public struct SpatialSettings
	{
		public float MinDistance;
		public float MaxDistance;
		public DistanceModel DistanceModel;
		public float RolloffFactor;
		public float DopplerFactor;
		public bool Is2D;
		public float ConeInnerAngle;
		public float ConeOuterAngle;
		public float ConeOuterVolume;
	}
}
