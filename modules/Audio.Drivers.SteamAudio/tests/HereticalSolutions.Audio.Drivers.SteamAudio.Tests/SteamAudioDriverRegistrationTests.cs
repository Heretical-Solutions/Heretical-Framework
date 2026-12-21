using System;
using System.Linq;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.SteamAudio.Tests
{
	/// <summary>
	/// Driver registration and catalog-identity tests.
	/// </summary>
	public class SteamAudioDriverRegistrationTests
	{
		[Test]
		public void Register_AddsDriverTypeToCatalog()
		{
			SteamAudioDriverRegistration.Register();
			Assert.IsTrue(DriverCatalog.RegisteredDriverTypes.Contains(typeof(SteamAudioDriver)));
		}

		[Test]
		public void Register_IsIdempotent()
		{
			SteamAudioDriverRegistration.Register();
			SteamAudioDriverRegistration.Register();
			SteamAudioDriverRegistration.Register();
			Assert.AreEqual(1, DriverCatalog.RegisteredDriverTypes.Count(t => t == typeof(SteamAudioDriver)));
		}

		[Test]
		public void DiscoverDrivers_InstantiatesSteamAudioDriver()
		{
			SteamAudioDriverRegistration.Register();
			var drivers = DriverCatalog.DiscoverDrivers();
			var steamaudio = drivers.FirstOrDefault(d => d.Info.Name == "Steam Audio");
			Assert.IsNotNull(steamaudio, "Steam Audio driver was not discovered after registration");
			Assert.IsInstanceOf<SteamAudioDriver>(steamaudio);
		}

		[Test]
		public void DriverInfo_MatchesDeclaredIdentity()
		{
			var info = new SteamAudioDriver().Info;
			Assert.AreEqual("Steam Audio", info.Name);
			StringAssert.Contains("phonon", info.Description);
			StringAssert.Contains("SDL2", info.Description);
			CollectionAssert.IsNotEmpty(info.SupportedPlatforms);
			CollectionAssert.Contains(info.SupportedPlatforms, "Windows");
			CollectionAssert.Contains(info.SupportedPlatforms, "Linux");
			Assert.IsTrue(info.IsBundled);
		}

		[Test]
		public void Capabilities_AreTruthful()
		{
			var driver = new SteamAudioDriver();
			Assert.AreEqual(
				AudioDriverCapabilities.Playback | AudioDriverCapabilities.Spatial | AudioDriverCapabilities.HRTF,
				driver.Capabilities);
			Assert.IsInstanceOf<ISpatialAudioDriver>(driver);
			Assert.IsInstanceOf<IHRTFDriver>(driver);
			Assert.IsNotNull(driver.GetCapability<IHRTFDriver>(), "Steam Audio declares HRTF support");
			Assert.IsNull(driver.GetCapability<IOcclusionDriver>(), "Steam Audio has no occlusion support (Simulator integration is future work)");
		}
	}
}