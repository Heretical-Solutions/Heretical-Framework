using System;

using NUnit.Framework;


namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Format-specific tests: JSON populate regression,
	/// XML surrogate round-trip, CSV embedded cells, YAML object limitation.
	/// Each behind its format's support define.
	/// </summary>
	[TestFixture]
	public class FormatSpecificTests
		: APersistenceV3TestFixture
	{
		[Serializable]
		public class PopulateDTO
		{
			public int Value;

			public string Name;
		}

#if JSON_SUPPORT
		[Test]
		public void JSON_Populate_ReturnsTrueOnSuccess()
		{
			// v2 Bug 1/2 regression: Populate must return true on success
			var jsonFactory = new HereticalSolutions.Persistence.JSON.Factories.JSONPersistenceFactory(
				loggerResolver: null);

			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildCachedStringMedium();

			serializer
				.New()
				.ToFormat(() => jsonFactory.BuildJSONSerializer())
				.AsMedium(() => medium)
				.Build(serializer);

			var source = new PopulateDTO { Value = 42, Name = "populated" };

			Assert.IsTrue(serializer.Serialize(
				typeof(PopulateDTO),
				source));

			var target = new PopulateDTO { Value = 0, Name = "stale" };

			Assert.IsTrue(
				serializer.Populate(
					typeof(PopulateDTO),
					target),
				"JSON Populate returned false on success (v2 Bug 1/2 regression)");

			Assert.AreEqual(42, target.Value);
			Assert.AreEqual("populated", target.Name);
		}
#endif

#if XML_SUPPORT
		[Test]
		public void XML_Dictionary_RoundTrips_ViaSurrogate()
		{
			// Path B: XML needs surrogates for dictionaries (CanHandleTypes = false)
			var xmlFactory = new HereticalSolutions.Persistence.XML.Factories.XMLPersistenceFactory(
				loggerResolver: null);

			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildCachedStringMedium();

			serializer
				.New()
				.ToFormat(() => xmlFactory.BuildXMLSerializer())
				.AsMedium(() => medium)
				.Build(serializer);

			var dictionary = new System.Collections.Generic.Dictionary<string, int>
			{
				["health"] = 100,
				["mana"] = 50
			};

			Assert.IsTrue(serializer.Serialize(
				typeof(System.Collections.Generic.Dictionary<string, int>),
				dictionary));

			Assert.IsTrue(serializer.Deserialize(
				typeof(System.Collections.Generic.Dictionary<string, int>),
				out var readBackObject));

			var readBack = (System.Collections.Generic.Dictionary<string, int>)readBackObject;

			Assert.AreEqual(2, readBack.Count);
			Assert.AreEqual(100, readBack["health"]);
			Assert.AreEqual(50, readBack["mana"]);
		}
#endif

#if YAML_SUPPORT
		[Test]
		public void YAML_Poco_RoundTrips()
		{
			var yamlFactory = new HereticalSolutions.Persistence.YAML.Factories.YAMLPersistenceFactory(
				loggerResolver: null);

			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildCachedStringMedium();

			serializer
				.New()
				.ToFormat(() => yamlFactory.BuildYAMLSerializer())
				.AsMedium(() => medium)
				.Build(serializer);

			var source = new PopulateDTO { Value = 7, Name = "yaml" };

			Assert.IsTrue(serializer.Serialize(
				typeof(PopulateDTO),
				source));

			Assert.IsTrue(serializer.Deserialize(
				typeof(PopulateDTO),
				out var readBackObject));

			var readBack = (PopulateDTO)readBackObject;

			Assert.AreEqual(7, readBack.Value);
			Assert.AreEqual("yaml", readBack.Name);
		}
#endif

#if CSV_SUPPORT
		[Test]
		public void CSV_PocoRow_RoundTrips()
		{
			var csvFactory = new HereticalSolutions.Persistence.CSV.Factories.CSVPersistenceFactory(
				loggerResolver: null);

			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildCachedStringMedium();

			serializer
				.New()
				.ToFormat(() => csvFactory.BuildCSVSerializer(includeHeader: true))
				.AsMedium(() => medium)
				.Build(serializer);

			var source = new PopulateDTO { Value = 3, Name = "csv" };

			Assert.IsTrue(serializer.Serialize(
				typeof(PopulateDTO),
				source));

			Assert.IsTrue(serializer.Deserialize(
				typeof(PopulateDTO),
				out var readBackObject));

			var readBack = (PopulateDTO)readBackObject;

			Assert.AreEqual(3, readBack.Value);
			Assert.AreEqual("csv", readBack.Name);
		}
#endif
	}
}
