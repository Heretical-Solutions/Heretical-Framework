using HereticalSolutions.Audio.Core;

namespace HereticalSolutions.Audio.Drivers.SteamAudio
{
	/// <summary>
	/// Registers the Steam Audio driver with the audio driver catalog.
	/// </summary>
	public static class SteamAudioDriverRegistration
	{
		/// <summary>Registers the driver. Idempotent.</summary>
		public static void Register()
		{
			DriverCatalog.RegisterDriverType(typeof(SteamAudioDriver));
		}
	}
}
