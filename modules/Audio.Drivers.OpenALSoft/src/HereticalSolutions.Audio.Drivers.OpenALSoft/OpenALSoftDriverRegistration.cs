using System;
using System.Collections.Generic;
using HereticalSolutions.Audio.Core;

namespace HereticalSolutions.Audio.Drivers.OpenALSoft
{
	/// <summary>
	/// Registers the OpenAL-Soft driver with the audio driver catalog.
	/// </summary>
	public static class OpenALSoftDriverRegistration
	{
		/// <summary>Registers the driver. Idempotent.</summary>
		public static void Register()
		{
			DriverCatalog.RegisterDriverType(typeof(OpenALSoftDriver));
		}
	}
}
