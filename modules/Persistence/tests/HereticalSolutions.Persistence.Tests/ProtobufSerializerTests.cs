using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Persistence.Protobuf;
using HereticalSolutions.Persistence.Protobuf.Factories;

using NUnit.Framework;
using ProtoBuf;

namespace HereticalSolutions.Persistence.Tests
{
#if PROTOBUF_SUPPORT
	[ProtoContract]
	public class TestProtobufPayload
	{
		[ProtoMember(
			1)]
		public int Value;

		[ProtoMember(
			2)]
		public string Name;
	}

	[TestFixture]
	public class ProtobufSerializerTests
		: APersistenceV3TestFixture
	{
		private ProtobufPersistenceFactory protobufFactory;

		[SetUp]
		public void ProtobufSetUp()
		{
			protobufFactory = new ProtobufPersistenceFactory(
				loggerResolver: null);
		}

		private HereticalSolutions.Persistence.ISerializer BuildProtobufSerializer(
			HereticalSolutions.Persistence.CachedBytesMedium medium)
		{
			var serializer = persistenceFactory.BuildSerializer();

			serializer
				.New()
				.ToProtobuf(
					protobufFactory)
				.AsMedium(
					() => medium)
				.Build(serializer);

			return serializer;
		}

		[Test]
		public void Protobuf_RoundTrips_ThroughCachedBytesMedium()
		{
			var medium = persistenceFactory.BuildCachedBytesMedium();

			var serializer = BuildProtobufSerializer(
				medium);

			var payload = new TestProtobufPayload
			{
				Value = 42,
				Name = "answer"
			};

			Assert.IsTrue(
				serializer.Serialize(
					payload));

			Assert.IsNotEmpty(
				medium.Value);

			Assert.IsTrue(
				serializer.Deserialize<TestProtobufPayload>(
					out var readBack));

			Assert.AreEqual(
				42,
				readBack.Value);

			Assert.AreEqual(
				"answer",
				readBack.Name);
		}

		[Test]
		public void Protobuf_RoundTrips_DefaultPayload_WithOmittedFields()
		{
			var medium = persistenceFactory.BuildCachedBytesMedium();

			var serializer = BuildProtobufSerializer(
				medium);

			Assert.IsTrue(
				serializer.Serialize(
					new TestProtobufPayload()));

			Assert.IsTrue(
				serializer.Deserialize<TestProtobufPayload>(
					out var readBack));

			Assert.AreEqual(
				0,
				readBack.Value);

			Assert.IsNull(
				readBack.Name);
		}

		[Test]
		public void Protobuf_Populate_ReturnsTrueOnReadableMedium()
		{
			var medium = persistenceFactory.BuildCachedBytesMedium();

			var serializer = BuildProtobufSerializer(
				medium);

			Assert.IsTrue(
				serializer.Serialize(
					typeof(
						TestProtobufPayload),
					new TestProtobufPayload
					{
						Value = 42,
						Name = "populated"
					}));

			// protobuf-net has no populate; the format characterizes readability.
			Assert.IsTrue(
				serializer.Populate(
					typeof(
						TestProtobufPayload),
					new TestProtobufPayload()));
		}

		[Test]
		public void Protobuf_Populate_ReturnsFalseOnUnreadableMedium()
		{
			var medium = persistenceFactory.BuildCachedBytesMedium();

			var serializer = BuildProtobufSerializer(
				medium);

			// A truncated varint field tag: the wire data is malformed.
			medium.Value = new byte[] { 0x08 };

			Assert.IsFalse(
				serializer.Populate(
					typeof(
						TestProtobufPayload),
					new TestProtobufPayload()));
		}

		[Test]
		public void Protobuf_Deserialize_InvalidPayload_ReturnsFalseWithDefault()
		{
			var medium = persistenceFactory.BuildCachedBytesMedium();

			var serializer = BuildProtobufSerializer(
				medium);

			medium.Value = new byte[] { 0x08 };

			Assert.IsFalse(
				serializer.Deserialize<TestProtobufPayload>(
					out var readBack));

			Assert.IsNull(
				readBack);
		}

		[Test]
		public void ProtobufPersistenceFactory_BuildsProtobufSerializer()
		{
			var serializer = protobufFactory.BuildProtobufSerializer();

			Assert.IsInstanceOf<
				ProtobufSerializer>(
				serializer);
		}

		[Test]
		public async Task Protobuf_Async_RoundTrips_ThroughCachedBytesMedium()
		{
			var serializer = persistenceFactory.BuildSerializer();

			var medium = persistenceFactory.BuildCachedBytesMedium();

			serializer
				.New()
				.ToProtobuf(
					protobufFactory)
				.AsMedium(
					() => medium)
				.WithFallbackToSync()
				.Build(serializer);

			var payload = new TestProtobufPayload
			{
				Value = 7,
				Name = "async"
			};

			var asyncSerializer = (
				IAsyncSerializer)serializer;

			Assert.IsTrue(
				await asyncSerializer.SerializeAsync(
					typeof(
						TestProtobufPayload),
					payload,
					default(
						AsyncExecutionContext)));

			var (success, readBackObject) = await asyncSerializer.DeserializeAsync(
				typeof(
					TestProtobufPayload),
				default(
					AsyncExecutionContext));

			Assert.IsTrue(
				success);

			var readBack = (
				TestProtobufPayload)readBackObject;

			Assert.AreEqual(
				7,
				readBack.Value);

			Assert.AreEqual(
				"async",
				readBack.Name);
		}
	}
#endif
}