using System;

using HereticalSolutions.Audio.Core;

namespace HereticalSolutions.SpatialAudio.MiniAudio
{
	/// <summary>
	/// Registers the miniaudio spatial audio backend with the audio driver
	/// catalog. Idempotent: repeated calls register the driver once.
	///
	/// Call this before constructing an <see cref="AudioEngine"/> or a
	/// <see cref="SpatialAudio.SpatialAudioEngine"/> so the catalog
	/// discovers the backend. The native miniaudio library is a tracked
	/// binary under lib/miniaudio and is not carried in this package; when it
	/// is not loadable the driver reports not-initialized rather than a fake
	/// success.
	/// </summary>
	public static class SpatialAudioMiniAudioRegistration
	{
		/// <summary>Registers the backend driver. Idempotent.</summary>
		public static void Register()
		{
			DriverCatalog.RegisterDriverType(typeof(SpatialAudioMiniAudioDriver));
		}
	}
}