using System.Reflection;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Persistence.CSV;
using HereticalSolutions.Persistence.CSV.Factories;

using NUnit.Framework;

namespace HereticalSolutions.Persistence.Tests
{
	public class TestCsvPayload
	{
		public int Value;

		public string Name;
	}

	[TestFixture]
	public class CSVSerializerTests
		: APersistenceV3TestFixture
	{
		private CSVPersistenceFactory csvFactory;

		[SetUp]
		public void CsvSetUp()
		{
			csvFactory = new CSVPersistenceFactory(
				loggerResolver: null);
		}

		private HereticalSolutions.Persistence.ISerializer BuildCsvSerializer(
			HereticalSolutions.Persistence.CachedStringMedium medium,
			bool includeHeader = true)
		{
			var serializer = persistenceFactory.BuildSerializer();

			serializer
				.New()
				.ToCSV(
					csvFactory,
					includeHeader)
				.AsMedium(
					() => medium)
				.Build(serializer);

			return serializer;
		}

		[Test]
		public void CSV_RoundTrips_ThroughCachedStringMedium()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildCsvSerializer(
				medium);

			var payload = new TestCsvPayload
			{
				Value = 42,
				Name = "answer"
			};

			Assert.IsTrue(
				serializer.Serialize(
					payload));

			StringAssert.Contains(
				"42",
				medium.Value);

			StringAssert.Contains(
				"answer",
				medium.Value);

			Assert.IsTrue(
				serializer.Deserialize<TestCsvPayload>(
					out var readBack));

			Assert.AreEqual(
				42,
				readBack.Value);

			Assert.AreEqual(
				"answer",
				readBack.Name);
		}

		[Test]
		public void CSV_Serialize_WithHeader_WritesMemberNames()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildCsvSerializer(
				medium,
				includeHeader: true);

			Assert.IsTrue(
				serializer.Serialize(
					new TestCsvPayload
					{
						Value = 1,
						Name = "named"
					}));

			StringAssert.Contains(
				"Value",
				medium.Value);

			StringAssert.Contains(
				"Name",
				medium.Value);
		}

		[Test]
		public void CSV_Serialize_WithoutHeader_OmitsMemberNames()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildCsvSerializer(
				medium,
				includeHeader: false);

			Assert.IsTrue(
				serializer.Serialize(
					new TestCsvPayload
					{
						Value = 1,
						Name = "named"
					}));

			StringAssert.DoesNotContain(
				"Value",
				medium.Value);

			StringAssert.DoesNotContain(
				"Name",
				medium.Value);
		}

		[Test]
		public void CSV_Populate_ReturnsTrueOnReadableMedium()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildCsvSerializer(
				medium);

			Assert.IsTrue(
				serializer.Serialize(
					typeof(
						TestCsvPayload),
					new TestCsvPayload
					{
						Value = 42,
						Name = "populated"
					}));

			// CsvHelper has no populate; the format characterizes readability.
			Assert.IsTrue(
				serializer.Populate(
					typeof(
						TestCsvPayload),
					new TestCsvPayload()));
		}

		[Test]
		public void CSV_Populate_ReturnsFalseOnUnreadableMedium()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildCsvSerializer(
				medium);

			medium.Value = "abc,def,ghi";

			Assert.IsFalse(
				serializer.Populate(
					typeof(
						TestCsvPayload),
					new TestCsvPayload()));
		}

		[Test]
		public void CSV_Deserialize_InvalidCsv_ReturnsFalseWithDefault()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildCsvSerializer(
				medium);

			medium.Value = "abc,def,ghi";

			Assert.IsFalse(
				serializer.Deserialize<TestCsvPayload>(
					out var readBack));

			Assert.IsNull(
				readBack);
		}

		[Test]
		public void CsvCellFormatAttribute_DefaultsToJsonInnerFormat()
		{
			var attribute = new CsvCellFormatAttribute();

			Assert.AreEqual(
				"json",
				attribute.InnerFormatId);
		}

		[Test]
		public void CsvCellFormatAttribute_CarriesExplicitInnerFormat()
		{
			var attribute = new CsvCellFormatAttribute(
				"seqbinary-base64");

			Assert.AreEqual(
				"seqbinary-base64",
				attribute.InnerFormatId);
		}

		[Test]
		public void CsvCellFormatAttribute_IsApplicableToFieldsAndProperties()
		{
			var field = typeof(
				AnnotatedPayload).GetField(
				"Embedded");

			var property = typeof(
				AnnotatedPayload).GetProperty(
				"EmbeddedProperty");

			Assert.IsNotNull(
				field.GetCustomAttribute<CsvCellFormatAttribute>());

			Assert.AreEqual(
				"json",
				field.GetCustomAttribute<CsvCellFormatAttribute>().InnerFormatId);

			Assert.IsNotNull(
				property.GetCustomAttribute<CsvCellFormatAttribute>());

			Assert.AreEqual(
				"seqbinary-base64",
				property.GetCustomAttribute<CsvCellFormatAttribute>().InnerFormatId);
		}

		[Test]
		public void CSVPersistenceFactory_BuildsCsvSerializer()
		{
			var serializer = csvFactory.BuildCSVSerializer();

			Assert.IsInstanceOf<
				CSVSerializer>(
				serializer);
		}

		[Test]
		public async Task CSV_Async_RoundTrips_ThroughCachedStringMedium()
		{
			var serializer = persistenceFactory.BuildSerializer();

			var medium = persistenceFactory.BuildCachedStringMedium();

			serializer
				.New()
				.ToCSV(
					csvFactory,
					true)
				.AsMedium(
					() => medium)
				.WithFallbackToSync()
				.Build(serializer);

			var payload = new TestCsvPayload
			{
				Value = 7,
				Name = "async"
			};

			var asyncSerializer = (
				IAsyncSerializer)serializer;

			Assert.IsTrue(
				await asyncSerializer.SerializeAsync(
					typeof(
						TestCsvPayload),
					payload,
					default(
						AsyncExecutionContext)));

			var (success, readBackObject) = await asyncSerializer.DeserializeAsync(
				typeof(
					TestCsvPayload),
				default(
					AsyncExecutionContext));

			Assert.IsTrue(
				success);

			var readBack = (
				TestCsvPayload)readBackObject;

			Assert.AreEqual(
				7,
				readBack.Value);

			Assert.AreEqual(
				"async",
				readBack.Name);
		}

		public class AnnotatedPayload
		{
			[CsvCellFormat]
			public TestCsvPayload Embedded;

			[CsvCellFormat(
				"seqbinary-base64")]
			public string EmbeddedProperty { get; set; }
		}
	}
}