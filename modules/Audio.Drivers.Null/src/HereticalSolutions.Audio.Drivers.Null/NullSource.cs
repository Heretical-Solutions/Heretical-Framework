using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.Null
{
	/// <summary>
	/// Null source template (test).
	/// </summary>
	public class NullSource : ISource
	{
		private readonly NullDriver driver;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public IBuffer Buffer { get; }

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

		/// <summary>Creates a null source template.</summary>
		public NullSource(NullDriver driver, IBuffer buffer, string name = null)
		{
			this.driver = driver ?? throw new ArgumentNullException(nameof(driver));
			Buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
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
