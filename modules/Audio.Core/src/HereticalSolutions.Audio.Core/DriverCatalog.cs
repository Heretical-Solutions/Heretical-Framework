using System;
using System.Collections.Generic;
using System.Linq;

namespace HereticalSolutions.Audio.Core
{
	/// <summary>
	/// Driver catalog for discovering registered drivers.
	/// </summary>
	public static class DriverCatalog
	{
		private static readonly List<Type> registeredDriverTypes = new List<Type>();

		static DriverCatalog()
		{
			// All known drivers registered manually (or via dynamic discovery)
			RegisterKnownDrivers();
		}

		/// <summary>
		/// Register all known drivers at startup.
		/// </summary>
		private static void RegisterKnownDrivers()
		{
			// Note: Audio.Core cannot reference driver assemblies (Lego layering —
			// drivers sit ABOVE Core). Concrete drivers register themselves via
			// [ModuleInitializer] in their own assemblies, or explicitly via the
			// Unity bootstrap. Here we register nothing; the Null driver is
			// registered by the Drivers.Null assembly.
		}

		/// <summary>
		/// Register a driver by its assembly-qualified type.
		/// </summary>
		public static void RegisterDriverType(Type driverType)
		{
			if (!registeredDriverTypes.Any(t => t == driverType))
				registeredDriverTypes.Add(driverType);
		}

		/// <summary>
		/// Check if a type is registered.
		/// </summary>
		private static bool IsRegistered(Type t) => registeredDriverTypes.Any(x => x == t);

		/// <summary>
		/// Registered driver types.
		/// </summary>
		public static IReadOnlyList<Type> RegisteredDriverTypes => registeredDriverTypes;

		/// <summary>
		/// Instantiates all registered drivers.
		/// </summary>
		public static IAudioDriver[] DiscoverDrivers()
		{
			var result = new List<IAudioDriver>();
			foreach (var type in registeredDriverTypes)
			{
				try
				{
					result.Add((IAudioDriver)Activator.CreateInstance(type));
				}
				catch
				{
					// Skip non-instantiable types
				}
			}
			return result.ToArray();
		}
	}
}
