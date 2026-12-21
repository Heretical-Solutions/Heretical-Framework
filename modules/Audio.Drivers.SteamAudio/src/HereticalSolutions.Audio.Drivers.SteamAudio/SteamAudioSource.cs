using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.SteamAudio
{
	/// <summary>
	/// Steam Audio source template wrapping a driver-owned buffer.
	/// </summary>
	public class SteamAudioSource : ISource
	{
		private readonly SteamAudioDriver driver;
		private readonly SteamAudioBuffer buffer;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public IBuffer Buffer => buffer;

		/// <inheritdoc/>
		public float DefaultVolume { get; set; } = 1f;

		/// <inheritdoc/>
		public float DefaultPitch { get; set; } = 1f;

		/// <inheritdoc/>
		public PlaybackMode DefaultPlaybackMode { get; set; } = PlaybackMode.OneShot;

		/// <inheritdoc/>
		public SpatialSettings Spatial { get; set; } = new SpatialSettings
		{
			MinDistance = 1f,
			MaxDistance = 1000f,
			DistanceModel = DistanceModel.Inverse,
			RolloffFactor = 1f,
			DopplerFactor = 1f
		};

		/// <inheritdoc/>
		public string[] Tags { get; set; } = Array.Empty<string>();

		/// <summary>Creates the source template.</summary>
		public SteamAudioSource(SteamAudioDriver driver, SteamAudioBuffer buffer, string name = null)
		{
			this.driver = driver ?? throw new ArgumentNullException(nameof(driver));
			this.buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
			Name = name ?? buffer.Name;
		}

		/// <inheritdoc/>
		public IVoice Play(VoicePlaybackSettings? overrides = null) =>
			driver.Play(this, overrides);

		/// <inheritdoc/>
		public IVoice PlayAt(Vector3 position, VoicePlaybackSettings? overrides = null) =>
			driver.PlayAt(this, position, overrides);

		/// <inheritdoc/>
		public void Dispose() { }
	}
}
