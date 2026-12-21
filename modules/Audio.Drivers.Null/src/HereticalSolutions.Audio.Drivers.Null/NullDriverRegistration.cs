using System;
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Audio.Core;

namespace HereticalSolutions.Audio.Drivers.Null
{
	/// <summary>
	/// Registers the Null driver with the audio driver catalog.
	/// </summary>
	public static class NullDriverRegistration
	{
		/// <summary>
		/// Registers the Null driver. Idempotent.
		/// </summary>
		public static void Register()
		{
			DriverCatalog.RegisterDriverType(typeof(NullDriver));
		}
	}
}
