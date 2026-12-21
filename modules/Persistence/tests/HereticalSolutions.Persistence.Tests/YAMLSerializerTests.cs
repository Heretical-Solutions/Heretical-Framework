using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Persistence.YAML;
using HereticalSolutions.Persistence.YAML.Factories;

using NUnit.Framework;

namespace HereticalSolutions.Persistence.Tests
{
	public class TestYamlPayload
	{
		public int Value;

		public string Name;
	}

	[TestFixture]
	public class YAMLSerializerTests
		: APersistenceV3TestFixture
	{
		private YAMLPersistenceFactory yamlFactory;

		[SetUp]
		public void YamlSetUp()
		{
			yamlFactory = new YAMLPersistenceFactory(
				loggerResolver: null);
		}

		private HereticalSolutions.Persistence.ISerializer BuildYamlSerializer(
			HereticalSolutions.Persistence.CachedStringMedium medium)
		{
			var serializer = persistenceFactory.BuildSerializer();

			serializer
				.New()
				.ToYAML(
					yamlFactory)
				.AsMedium(
					() => medium)
				.Build(serializer);

			return serializer;
		}

		[Test]
		public void YAML_RoundTrips_ThroughCachedStringMedium()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildYamlSerializer(
				medium);

			var payload = new TestYamlPayload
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
				serializer.Deserialize<TestYamlPayload>(
					out var readBack));

			Assert.AreEqual(
				42,
				readBack.Value);

			Assert.AreEqual(
				"answer",
				readBack.Name);
		}

		[Test]
		public void YAML_RoundTrips_TypeBased_ThroughCachedStringMedium()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildYamlSerializer(
				medium);

			Assert.IsTrue(
				serializer.Serialize(
					typeof(
						TestYamlPayload),
					new TestYamlPayload
					{
						Value = 7,
						Name = "typed"
					}));

			Assert.IsTrue(
				serializer.Deserialize(
					typeof(
						TestYamlPayload),
					out var readBackObject));

			var readBack = (
				TestYamlPayload)readBackObject;

			Assert.AreEqual(
				7,
				readBack.Value);

			Assert.AreEqual(
				"typed",
				readBack.Name);
		}

		[Test]
		public void YAML_Serialize_WritesMappingKeysAndValues()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildYamlSerializer(
				medium);

			Assert.IsTrue(
				serializer.Serialize(
					new TestYamlPayload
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
		public void YAML_Populate_ReturnsTrueOnReadableMedium()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildYamlSerializer(
				medium);

			Assert.IsTrue(
				serializer.Serialize(
					typeof(
						TestYamlPayload),
					new TestYamlPayload
					{
						Value = 42,
						Name = "populated"
					}));

			// YamlDotNet has no populate; the format characterizes readability.
			Assert.IsTrue(
				serializer.Populate(
					typeof(
						TestYamlPayload),
					new TestYamlPayload()));
		}

		[Test]
		public void YAML_Populate_ReturnsFalseOnMalformedYaml()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildYamlSerializer(
				medium);

			medium.Value = "{ [unclosed";

			Assert.IsFalse(
				serializer.Populate(
					typeof(
						TestYamlPayload),
					new TestYamlPayload()));
		}

		[Test]
		public void YAML_Deserialize_MalformedYaml_ReturnsFalseWithDefault()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildYamlSerializer(
				medium);

			medium.Value = "{ [unclosed";

			Assert.IsFalse(
				serializer.Deserialize<TestYamlPayload>(
					out var readBack));

			Assert.IsNull(
				readBack);
		}

		[Test]
		public void YAMLPersistenceFactory_BuildsYamlSerializer()
		{
			var serializer = yamlFactory.BuildYAMLSerializer();

			Assert.IsInstanceOf<
				YAMLSerializer>(
				serializer);
		}

		[Test]
		public async Task YAML_Async_RoundTrips_ThroughCachedStringMedium()
		{
			var serializer = persistenceFactory.BuildSerializer();

			var medium = persistenceFactory.BuildCachedStringMedium();

			serializer
				.New()
				.ToYAML(
					yamlFactory)
				.AsMedium(
					() => medium)
				.WithFallbackToSync()
				.Build(serializer);

			var payload = new TestYamlPayload
			{
				Value = 7,
				Name = "async"
			};

			var asyncSerializer = (
				IAsyncSerializer)serializer;

			Assert.IsTrue(
				await asyncSerializer.SerializeAsync(
					typeof(
						TestYamlPayload),
					payload,
					default(
						AsyncExecutionContext)));

			var (success, readBackObject) = await asyncSerializer.DeserializeAsync(
				typeof(
					TestYamlPayload),
				default(
					AsyncExecutionContext));

			Assert.IsTrue(
				success);

			var readBack = (
				TestYamlPayload)readBackObject;

			Assert.AreEqual(
				7,
				readBack.Value);

			Assert.AreEqual(
				"async",
				readBack.Name);
		}
	}
}