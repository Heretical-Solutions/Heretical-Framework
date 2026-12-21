using HereticalSolutions.Audio.Core;

namespace HereticalSolutions.Audio.Drivers.SoLoud
{
	/// <summary>
	/// Registers the SoLoud driver with the audio driver catalog.
	/// </summary>
	public static class SoLoudDriverRegistration
	{
		/// <summary>Registers the driver. Idempotent.</summary>
		public static void Register()
		{
			DriverCatalog.RegisterDriverType(typeof(SoLoudDriver));
		}
	}
}
