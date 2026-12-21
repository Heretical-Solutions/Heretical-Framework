using System;
using System.Linq;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen.Tests
{
	/// <summary>
	/// Driver registration and catalog-identity tests.
	/// </summary>
	public class ResonanceAudioDriverRegistrationTests
	{
		[Test]
		public void Register_AddsDriverTypeToCatalog()
		{
			ResonanceAudioDriverRegistration.Register();
			Assert.IsTrue(DriverCatalog.RegisteredDriverTypes.Contains(typeof(ResonanceAudioDriver)));
		}

		[Test]
		public void Register_IsIdempotent()
		{
			ResonanceAudioDriverRegistration.Register();
			ResonanceAudioDriverRegistration.Register();
			ResonanceAudioDriverRegistration.Register();
			Assert.AreEqual(1, DriverCatalog.RegisteredDriverTypes.Count(t => t == typeof(ResonanceAudioDriver)));
		}

		[Test]
		public void DiscoverDrivers_InstantiatesResonanceAudioDriver()
		{
			ResonanceAudioDriverRegistration.Register();
			var drivers = DriverCatalog.DiscoverDrivers();
			var resonance = drivers.FirstOrDefault(d => d.Info.Name == "Resonance Audio (Frozen)");
			Assert.IsNotNull(resonance, "Resonance Audio driver was not discovered after registration");
			Assert.IsInstanceOf<ResonanceAudioDriver>(resonance);
		}

		[Test]
		public void DriverInfo_MatchesDeclaredIdentity()
		{
			var info = new ResonanceAudioDriver().Info;
			Assert.AreEqual("Resonance Audio (Frozen)", info.Name);
			StringAssert.Contains("Resonance Audio", info.Description);
			StringAssert.Contains("SDL2", info.Description);
			CollectionAssert.IsNotEmpty(info.SupportedPlatforms);
			CollectionAssert.Contains(info.SupportedPlatforms, "Windows");
			CollectionAssert.Contains(info.SupportedPlatforms, "Linux");
			Assert.IsFalse(info.IsBundled, "The fork-built native is deployed from lib/, not bundled in the package");
		}

		[Test]
		public void Capabilities_AreTruthful()
		{
			var driver = new ResonanceAudioDriver();
			Assert.AreEqual(
				AudioDriverCapabilities.Playback | AudioDriverCapabilities.Spatial | AudioDriverCapabilities.HRTF,
				driver.Capabilities);
			Assert.IsInstanceOf<ISpatialAudioDriver>(driver);
			Assert.IsInstanceOf<IHRTFDriver>(driver);
			Assert.IsNotNull(driver.GetCapability<IHRTFDriver>(), "Resonance Audio declares binaural HRTF support");
			Assert.IsNull(driver.GetCapability<IOcclusionDriver>(), "Frozen upstream: no occlusion support");
			Assert.IsNull(driver.GetCapability<IEnvironmentalDriver>(), "Frozen upstream: room effects bound but unwired; no environmental capability");
			Assert.IsNull(driver.GetCapability<IAmbisonicsDriver>(), "Frozen upstream: no ambisonics support");
			Assert.IsNull(driver.GetCapability<IStreamingDriver>(), "No streaming capability (CreateStreamingBuffer decodes like CreateBufferFromFile)");
		}
	}
}