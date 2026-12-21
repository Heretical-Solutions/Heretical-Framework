using System;
using System.Linq;
using HereticalSolutions.Audio.Core.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.Core.Tests
{
	public class CatalogStubAlpha : TestAudioDriver
	{
		public CatalogStubAlpha() => DriverName = "CatalogStubAlpha";
	}

	public class CatalogNonInstantiable
	{
		public CatalogNonInstantiable(string requiredParameter) { }
	}

	/// <summary>
	/// Tests for the static driver catalog. The catalog is process-wide shared state:
	/// registration is deduplicated and DiscoverDrivers skips non-instantiable types.
	/// Assertions use containment (never exact counts) so the fixture tolerates other
	/// fixtures' registrations.
	/// </summary>
	[TestFixture]
	public class DriverCatalogTests
	{
		[OneTimeSetUp]
		public void OneTimeSetUp()
		{
			DriverCatalog.RegisterDriverType(typeof(CatalogStubAlpha));
			DriverCatalog.RegisterDriverType(typeof(CatalogNonInstantiable));
		}

		[Test]
		public void RegisterDriverType_IsDeduplicated()
		{
			DriverCatalog.RegisterDriverType(typeof(CatalogStubAlpha));
			DriverCatalog.RegisterDriverType(typeof(CatalogStubAlpha));

			int occurrences = DriverCatalog.RegisteredDriverTypes.Count(t => t == typeof(CatalogStubAlpha));
			Assert.That(occurrences, Is.EqualTo(1));
		}

		[Test]
		public void RegisteredDriverTypes_ContainsRegisteredType()
		{
			Assert.That(DriverCatalog.RegisteredDriverTypes.Contains(typeof(CatalogStubAlpha)), Is.True);
		}

		[Test]
		public void DiscoverDrivers_InstantiatesRegisteredTypes()
		{
			IAudioDriver[] drivers = DriverCatalog.DiscoverDrivers();

			Assert.That(drivers.Any(d => d is CatalogStubAlpha), Is.True);
			Assert.That(
				drivers.First(d => d is CatalogStubAlpha).Info.Name,
				Is.EqualTo("CatalogStubAlpha"));
		}

		[Test]
		public void DiscoverDrivers_SkipsNonInstantiableTypes()
		{
			Assert.That(() => DriverCatalog.DiscoverDrivers(), Throws.Nothing);
			Assert.That(
				DriverCatalog.DiscoverDrivers().Any(d => d.GetType() == typeof(CatalogNonInstantiable)),
				Is.False,
				"types without a parameterless constructor must be skipped, not thrown");
		}
	}
}