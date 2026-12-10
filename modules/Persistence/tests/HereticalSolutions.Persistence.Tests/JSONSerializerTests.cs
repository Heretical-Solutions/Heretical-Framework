using System;

using HereticalSolutions.Persistence.JSON;
using HereticalSolutions.Persistence.JSON.Factories;
using HereticalSolutions.TypeConversion.JSON.Factories;

using Newtonsoft.Json.Serialization;

using NUnit.Framework;

namespace HereticalSolutions.Persistence.Tests
{
	public class TestJsonPayload
	{
		public int Value;

		public string Name;
	}

	public class ThrowingBinder
		: ISerializationBinder
	{
		public Type BindToType(
			string assemblyName,
			string typeName)
		{
			throw new InvalidOperationException(
				$"Unknown type {typeName}");
		}

		public void BindToName(
			Type serializedType,
			out string assemblyName,
			out string typeName)
		{
			assemblyName = "recorded-assembly";

			typeName = "recorded-type";
		}
	}

	public class RecordingBinder
		: ISerializationBinder
	{
		public Type LastSerializedType { get; private set; }

		public Type BindToType(
			string assemblyName,
			string typeName)
		{
			return typeof(
				TestJsonPayload);
		}

		public void BindToName(
			Type serializedType,
			out string assemblyName,
			out string typeName)
		{
			LastSerializedType = serializedType;

			assemblyName = "recorded-assembly";

			typeName = "recorded-type";
		}
	}

	[TestFixture]
	public class JSONSerializerTests
		: APersistenceV3TestFixture
	{
		private JSONPersistenceFactory jsonFactory;

		[SetUp]
		public void JsonSetUp()
		{
			jsonFactory = new JSONPersistenceFactory(
				loggerResolver: null);
		}

		private HereticalSolutions.Persistence.ISerializer BuildJsonSerializer(
			HereticalSolutions.Persistence.CachedStringMedium medium)
		{
			var serializer = persistenceFactory.BuildSerializer();

			serializer
				.New()
				.ToFormat(
					() => jsonFactory.BuildJSONSerializer())
				.AsMedium(
					() => medium)
				.Build(serializer);

			return serializer;
		}

		[Test]
		public void JSON_RoundTrips_ThroughCachedStringMedium()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildJsonSerializer(
				medium);

			var payload = new TestJsonPayload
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
				serializer.Deserialize<TestJsonPayload>(
					out var readBack));

			Assert.AreEqual(
				42,
				readBack.Value);

			Assert.AreEqual(
				"answer",
				readBack.Name);
		}

		[Test]
		public void JSON_Populate_ReturnsTrueOnSuccess()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildJsonSerializer(
				medium);

			var source = new TestJsonPayload
			{
				Value = 42,
				Name = "populated"
			};

			Assert.IsTrue(
				serializer.Serialize(
					typeof(
						TestJsonPayload),
					source));

			var target = new TestJsonPayload();

			Assert.IsTrue(
				serializer.Populate(
					typeof(
						TestJsonPayload),
					target));

			Assert.AreEqual(
				42,
				target.Value);

			Assert.AreEqual(
				"populated",
				target.Name);
		}

		[Test]
		public void JSON_Deserialize_InvalidJson_ReturnsFalseWithDefault()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var serializer = BuildJsonSerializer(
				medium);

			medium.Value = "{not valid json";

			Assert.IsFalse(
				serializer.Deserialize<TestJsonPayload>(
					out var readBack));

			Assert.IsNull(
				readBack);
		}

		[Test]
		public void JsonSerializationBinder_BindToType_WrapsFailureInBinderException()
		{
			var binder = new JsonSerializationBinder(
				new ThrowingBinder());

			Assert.Throws<
				JsonSerializationBinderException>(
				() => binder.BindToType(
					"assembly",
					"Missing.Type"));
		}

		[Test]
		public void JsonSerializationBinder_BindToName_DelegatesToInnerBinder()
		{
			var inner = new RecordingBinder();

			var binder = new JsonSerializationBinder(
				inner);

			binder.BindToName(
				typeof(
					TestJsonPayload),
				out string assemblyName,
				out string typeName);

			Assert.AreEqual(
				"recorded-assembly",
				assemblyName);

			Assert.AreEqual(
				"recorded-type",
				typeName);

			Assert.AreEqual(
				typeof(
					TestJsonPayload),
				inner.LastSerializedType);
		}

		[Test]
		public void JsonSerializationBinder_NullInnerBinder_Throws()
		{
			Assert.Throws<
				ArgumentNullException>(
				() => new JsonSerializationBinder(
					binder: null));
		}

		[Test]
		public void JSONTypeConversionFactory_Jsonifier_RoundTripsThroughRealJson()
		{
			var conversionFactory = new JSONTypeConversionFactory(
				persistenceFactory,
				jsonFactory);

			var jsonifier = conversionFactory.BuildJSONifier();

			string json = jsonifier.ToJSON(
				new TestJsonPayload
				{
					Value = 42,
					Name = "answer"
				});

			Assert.IsNotNull(
				json);

			StringAssert.Contains(
				"42",
				json);

			Assert.IsTrue(
				jsonifier.TryFromJSON<TestJsonPayload>(
					json,
					out var readBack));

			Assert.AreEqual(
				42,
				readBack.Value);

			Assert.AreEqual(
				"answer",
				readBack.Name);
		}

		[Test]
		public void JSONTypeConversionFactory_StringConverter_UsesJsonifierForNonPrimitives()
		{
			var conversionFactory = new JSONTypeConversionFactory(
				persistenceFactory,
				jsonFactory);

			var stringConverter = conversionFactory.BuildStringConverterWithJSONifier();

			Assert.IsTrue(
				stringConverter.ConvertToTargetType(
					new TestJsonPayload
					{
						Value = 7,
						Name = "seven"
					},
					out string json));

			StringAssert.Contains(
				"seven",
				json);

			Assert.IsTrue(
				stringConverter.ConvertFromTargetType<TestJsonPayload>(
					json,
					out var payload));

			Assert.AreEqual(
				7,
				payload.Value);

			Assert.AreEqual(
				"seven",
				payload.Name);

			Assert.IsTrue(
				stringConverter.ConvertFromTargetType(
					"42",
					out int primitive));

			Assert.AreEqual(
				42,
				primitive);
		}
	}
}