using System.Linq;
using HereticalSolutions.Audio.Core;
using NUnit.Framework;

namespace HereticalSolutions.SpatialAudio.MiniAudio.Tests
{
	/// <summary>
	/// Catalog registration contract: idempotent registration and
	/// discovery instantiation of the spatial backend driver.
	/// </summary>
	[TestFixture]
	public class SpatialAudioMiniAudioRegistrationTests
	{
		[Test]
		public void Register_IsIdempotent()
		{
			SpatialAudioMiniAudioRegistration.Register();
			SpatialAudioMiniAudioRegistration.Register();

			int count = DriverCatalog.RegisteredDriverTypes.Count(t => t == typeof(SpatialAudioMiniAudioDriver));
			Assert.AreEqual(1, count);
		}

		[Test]
		public void DiscoverDrivers_InstantiatesRegisteredSpatialDriver()
		{
			SpatialAudioMiniAudioRegistration.Register();

			var drivers = DriverCatalog.DiscoverDrivers();
			Assert.IsTrue(drivers.Any(d => d is SpatialAudioMiniAudioDriver && d.Info.Name == "MiniAudio Spatial"));
		}
	}
}