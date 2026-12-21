using System;
using System.Linq;
using HereticalSolutions.Audio.Core;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Drivers.OpenALSoft.Tests
{
	/// <summary>
	/// Tests for the driver's catalog registration surface. The catalog is
	/// process-wide shared state: assertions use containment (never exact counts)
	/// so the fixture tolerates other fixtures' registrations. Registration and
	/// discovery never touch an OpenAL device.
	/// </summary>
	[TestFixture]
	public class OpenALSoftDriverRegistrationTests
	{
		[OneTimeSetUp]
		public void OneTimeSetUp()
		{
			OpenALSoftDriverRegistration.Register();
		}

		[Test]
		public void Register_AddsDriverToCatalog()
		{
			Assert.That(
				DriverCatalog.RegisteredDriverTypes.Contains(typeof(OpenALSoftDriver)),
				Is.True);
		}

		[Test]
		public void Register_IsIdempotent()
		{
			OpenALSoftDriverRegistration.Register();
			OpenALSoftDriverRegistration.Register();

			int occurrences = DriverCatalog.RegisteredDriverTypes.Count(t => t == typeof(OpenALSoftDriver));
			Assert.That(occurrences, Is.EqualTo(1));
		}

		[Test]
		public void DiscoverDrivers_InstantiatesOpenALSoftDriver()
		{
			IAudioDriver[] drivers = DriverCatalog.DiscoverDrivers();

			var discovered = drivers.OfType<OpenALSoftDriver>().ToArray();
			Assert.That(discovered, Has.Length.EqualTo(1));
			Assert.That(discovered[0].Info.Name, Is.EqualTo("OpenAL-Soft"));
			Assert.That(discovered[0].IsInitialized, Is.False);
		}
	}
}