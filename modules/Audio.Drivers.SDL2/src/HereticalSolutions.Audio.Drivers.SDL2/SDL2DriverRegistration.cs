using HereticalSolutions.Audio.Core;

namespace HereticalSolutions.Audio.Drivers.SDL2
{
	/// <summary>
	/// Registers the SDL2 driver with the audio driver catalog.
	/// </summary>
	public static class SDL2DriverRegistration
	{
		/// <summary>Registers the driver. Idempotent.</summary>
		public static void Register()
		{
			DriverCatalog.RegisterDriverType(typeof(SDL2Driver));
		}
	}
}
