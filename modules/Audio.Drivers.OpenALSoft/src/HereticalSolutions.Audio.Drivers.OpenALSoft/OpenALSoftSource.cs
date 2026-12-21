using System;
using System.Numerics;

namespace HereticalSolutions.Audio.Drivers.OpenALSoft
{
	/// <summary>
	/// OpenAL-Soft source template. Holds an IBuffer + default playback settings.
	/// Spawns voices via the owning driver.
	/// </summary>
	public class OpenALSoftSource : ISource
	{
		private readonly OpenALSoftDriver driver;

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

		/// <summary>Creates an OpenAL-Soft source template wrapping a buffer.</summary>
		public OpenALSoftSource(OpenALSoftDriver driver, IBuffer buffer, string name = null)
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
		public void Dispose()
		{
			// Nothing to teardown; buffer is owned by the driver.
		}
	}
}
