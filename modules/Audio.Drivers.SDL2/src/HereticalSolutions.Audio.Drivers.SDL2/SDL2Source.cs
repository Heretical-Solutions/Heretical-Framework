using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.SDL2
{
	/// <summary>
	/// SDL2 source template wrapping an SDL2Buffer.
	/// </summary>
	public class SDL2Source : ISource
	{
		private readonly SDL2Driver driver;
		private readonly SDL2Buffer buffer;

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

		/// <summary>Create the source template.</summary>
		public SDL2Source(SDL2Driver driver, SDL2Buffer buffer, string name = null)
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
