using System.Linq;
using HereticalSolutions.Audio.Core;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.MiniAudio.Tests
{
	/// <summary>
	/// Catalog registration contract: idempotent registration and
	/// discovery instantiation of the MiniAudio driver.
	/// </summary>
	[TestFixture]
	public class MiniAudioDriverRegistrationTests
	{
		[Test]
		public void Register_IsIdempotent()
		{
			MiniAudioDriverRegistration.Register();
			MiniAudioDriverRegistration.Register();

			int count = DriverCatalog.RegisteredDriverTypes.Count(t => t == typeof(MiniAudioDriver));
			Assert.AreEqual(1, count);
		}

		[Test]
		public void DiscoverDrivers_InstantiatesRegisteredMiniAudioDriver()
		{
			MiniAudioDriverRegistration.Register();

			var drivers = DriverCatalog.DiscoverDrivers();
			Assert.IsTrue(drivers.Any(d => d is MiniAudioDriver && d.Info.Name == "MiniAudio"));
		}
	}
}