using System;
using System.Linq;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.Null.Tests
{
	/// <summary>
	/// Driver registration and catalog-identity tests for the Null driver.
	/// The catalog is static process-wide state with no reset API, so assertions
	/// are membership/dedup-based and never depend on other registrations.
	/// </summary>
	public class NullDriverRegistrationTests
	{
		[Test]
		public void Register_AddsDriverTypeToCatalog()
		{
			NullDriverRegistration.Register();

			Assert.IsTrue(
				DriverCatalog.RegisteredDriverTypes.Contains(typeof(NullDriver)),
				"NullDriver must be registered in the driver catalog");
		}

		[Test]
		public void Register_IsIdempotent()
		{
			NullDriverRegistration.Register();
			NullDriverRegistration.Register();
			NullDriverRegistration.Register();

			Assert.AreEqual(
				1,
				DriverCatalog.RegisteredDriverTypes.Count(t => t == typeof(NullDriver)),
				"Repeated registration must not duplicate the driver type");
		}

		[Test]
		public void DiscoverDrivers_InstantiatesNullDriver()
		{
			NullDriverRegistration.Register();

			IAudioDriver[] drivers = DriverCatalog.DiscoverDrivers();
			var nullDriver = drivers.FirstOrDefault(d => d.Info.Name == "Null");

			Assert.IsNotNull(nullDriver, "Null driver was not discovered after registration");
			Assert.IsInstanceOf<NullDriver>(nullDriver);
		}

		[Test]
		public void DriverInfo_MatchesDeclaredIdentity()
		{
			var info = new NullDriver().Info;

			Assert.AreEqual("Null", info.Name);
			StringAssert.Contains("Test driver", info.Description);
			CollectionAssert.IsNotEmpty(info.SupportedPlatforms);
			CollectionAssert.Contains(info.SupportedPlatforms, "Any");
			Assert.IsFalse(info.IsBundled, "The null driver is a test driver and is not bundled");
		}

		[Test]
		public void Capabilities_AreTruthful()
		{
			var driver = new NullDriver();

			Assert.AreEqual(
				AudioDriverCapabilities.Playback | AudioDriverCapabilities.Spatial | AudioDriverCapabilities.ExternalVoice,
				driver.Capabilities);
			Assert.IsInstanceOf<ISpatialAudioDriver>(driver);
			Assert.IsInstanceOf<IExternalVoiceSourceDriver>(driver);
			Assert.AreSame(driver, driver.GetCapability<ISpatialAudioDriver>());
			Assert.AreSame(driver, driver.GetCapability<IExternalVoiceSourceDriver>());
			Assert.IsNull(driver.GetCapability<IHRTFDriver>(), "The null driver has no HRTF support");
			Assert.IsNull(driver.GetCapability<IOcclusionDriver>(), "The null driver has no occlusion support");
		}
	}
}