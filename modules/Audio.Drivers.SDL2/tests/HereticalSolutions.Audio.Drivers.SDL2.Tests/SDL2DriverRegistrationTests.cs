using System;
using System.Linq;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.SDL2.Tests
{
	/// <summary>
	/// Driver-catalog registration tests for the SDL2 driver.
	/// The catalog is static process-wide state with no reset API, so assertions
	/// are membership/dedup-based and never depend on other registrations.
	/// </summary>
	[TestFixture]
	public class SDL2DriverRegistrationTests
	{
		[Test]
		public void Register_AddsDriverTypeToCatalog()
		{
			SDL2DriverRegistration.Register();

			Assert.IsTrue(
				DriverCatalog.RegisteredDriverTypes.Contains(typeof(SDL2Driver)),
				"SDL2Driver must be registered in the driver catalog");
		}

		[Test]
		public void Register_IsIdempotent()
		{
			SDL2DriverRegistration.Register();
			int before = DriverCatalog.RegisteredDriverTypes.Count(t => t == typeof(SDL2Driver));

			SDL2DriverRegistration.Register();
			SDL2DriverRegistration.Register();
			int after = DriverCatalog.RegisteredDriverTypes.Count(t => t == typeof(SDL2Driver));

			Assert.AreEqual(1, before);
			Assert.AreEqual(before, after, "Repeated registration must not duplicate the driver type");
		}

		[Test]
		public void DiscoverDrivers_InstantiatesSDL2Driver()
		{
			SDL2DriverRegistration.Register();

			IAudioDriver[] drivers = DriverCatalog.DiscoverDrivers();

			Assert.IsTrue(
				drivers.Any(d => d is SDL2Driver),
				"Catalog discovery must instantiate the registered SDL2 driver");
		}
	}
}