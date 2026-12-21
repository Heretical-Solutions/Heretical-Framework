using System;
using System.Linq;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.SoLoud.Tests
{
	/// <summary>
	/// Driver registration and catalog-identity tests.
	/// </summary>
	public class SoLoudDriverRegistrationTests
	{
		[Test]
		public void Register_AddsDriverTypeToCatalog()
		{
			SoLoudDriverRegistration.Register();
			Assert.IsTrue(DriverCatalog.RegisteredDriverTypes.Contains(typeof(SoLoudDriver)));
		}

		[Test]
		public void Register_IsIdempotent()
		{
			SoLoudDriverRegistration.Register();
			SoLoudDriverRegistration.Register();
			SoLoudDriverRegistration.Register();
			Assert.AreEqual(1, DriverCatalog.RegisteredDriverTypes.Count(t => t == typeof(SoLoudDriver)));
		}

		[Test]
		public void DiscoverDrivers_InstantiatesSoLoudDriver()
		{
			SoLoudDriverRegistration.Register();
			var drivers = DriverCatalog.DiscoverDrivers();
			var soloud = drivers.FirstOrDefault(d => d.Info.Name == "SoLoud");
			Assert.IsNotNull(soloud, "SoLoud driver was not discovered after registration");
			Assert.IsInstanceOf<SoLoudDriver>(soloud);
		}

		[Test]
		public void DriverInfo_MatchesDeclaredIdentity()
		{
			var info = new SoLoudDriver().Info;
			Assert.AreEqual("SoLoud", info.Name);
			StringAssert.Contains("Sharploud", info.Description);
			CollectionAssert.IsNotEmpty(info.SupportedPlatforms);
			foreach (var platform in new[] { "Windows", "macOS", "Linux", "Android", "iOS" })
				CollectionAssert.Contains(info.SupportedPlatforms, platform);
			Assert.IsTrue(info.IsBundled);
		}

		[Test]
		public void Capabilities_AreTruthful()
		{
			var driver = new SoLoudDriver();
			Assert.AreEqual(
				AudioDriverCapabilities.Playback | AudioDriverCapabilities.Spatial | AudioDriverCapabilities.Streaming,
				driver.Capabilities);
			Assert.IsInstanceOf<ISpatialAudioDriver>(driver);
			Assert.IsNull(driver.GetCapability<IHRTFDriver>(), "SoLoud has no HRTF support");
			Assert.IsNull(driver.GetCapability<IOcclusionDriver>(), "SoLoud has no occlusion support");
			Assert.AreSame(driver, driver.GetCapability<ISpatialAudioDriver>());
		}
	}
}