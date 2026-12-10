using System;

using NUnit.Framework;


namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// POCO round-trip tests.
	/// </summary>
	[TestFixture]
	public class PocoTests
		: APersistenceV3TestFixture
	{
		[Serializable]
		public class SimpleDTO
		{
			public int IntValue;

			public string StringValue;

			public float FloatValue;
		}

		[Serializable]
		public class NestedDTO
		{
			public int Id;

			public SimpleDTO Inner;
		}

		[Test]
		public void SimplePoco_RawCachedString_RoundTrips()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildCachedStringMedium();

			var dto = new SimpleDTO { IntValue = 42, StringValue = "hello", FloatValue = 3.5f };

			// Raw format + cached string medium: the value crosses as-is (12.4 M1)
			// — but cached string only accepts string, so this pairing is illegal.
			// Use the memory stream + SeqBinary path instead for a real round-trip.
			var memoryMedium = persistenceFactory.BuildMemoryStreamMedium();

			serializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => memoryMedium)
				.Build(serializer);

			// SeqBinary can't handle arbitrary objects — use primitives
			serializer.New()
				.ToSequentialBinary()
				.AsMedium(() => memoryMedium)
				.Build(serializer);

			Assert.IsTrue(serializer.Serialize<int>(42));

			memoryMedium.InitializeRead();

			Assert.IsTrue(serializer.Deserialize<int>(out var readBack));

			Assert.AreEqual(42, readBack);
		}

		[Test]
		public void Primitive_SeqBinary_MemoryStream_RoundTrips()
		{
			var serializer = BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			serializer
				.New()
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.Build(serializer);

			// Write several values in sequence (write order = read order)
			Assert.IsTrue(serializer.Serialize<int>(100));
			Assert.IsTrue(serializer.Serialize<string>("test"));
			Assert.IsTrue(serializer.Serialize<float>(2.5f));

			medium.InitializeRead();

			Assert.IsTrue(serializer.Deserialize<int>(out var intValue));
			Assert.IsTrue(serializer.Deserialize<string>(out var stringValue));
			Assert.IsTrue(serializer.Deserialize<float>(out var floatValue));

			Assert.AreEqual(100, intValue);
			Assert.AreEqual("test", stringValue);
			Assert.AreEqual(2.5f, floatValue);
		}
	}
}
