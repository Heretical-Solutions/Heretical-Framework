using NUnit.Framework;

namespace HereticalSolutions.TypeConversion.Tests
{
	[TestFixture]
	public class TypeConverterWithSerializerTests
	{
		private StubStringMedium medium;

		private StubSerializer serializer;

		private TypeConverterWithSerializer<string> converter;

		[SetUp]
		public void SetUp()
		{
			medium = new StubStringMedium();

			serializer = new StubSerializer(
				medium);

			converter = new TypeConverterWithSerializer<string>(
				serializer,
				medium);
		}

		[Test]
		public void ConvertToTargetType_SerializesThenReadsBackFromMedium()
		{
			Assert.IsTrue(
				converter.ConvertToTargetType(
					42,
					out string result));

			Assert.AreEqual(
				"42",
				result);

			Assert.AreEqual(
				"42",
				medium.Value);
		}

		[Test]
		public void ConvertToTargetType_NonGeneric_SerializesThenReadsBackFromMedium()
		{
			Assert.IsTrue(
				converter.ConvertToTargetType(
					typeof(int),
					42,
					out string result));

			Assert.AreEqual(
				"42",
				result);
		}

		[Test]
		public void ConvertToTargetType_SerializerFails_ReturnsFalseWithDefault()
		{
			serializer.SerializeSucceeds = false;

			Assert.IsFalse(
				converter.ConvertToTargetType(
					42,
					out string result));

			Assert.IsNull(
				result);
		}

		[Test]
		public void ConvertToTargetType_MediumReadFails_ReturnsFalseWithDefault()
		{
			medium.AcceptsReads = false;

			Assert.IsFalse(
				converter.ConvertToTargetType(
					42,
					out string result));

			Assert.IsNull(
				result);
		}

		[Test]
		public void ConvertFromTargetType_WritesToMediumThenDeserializes()
		{
			Assert.IsTrue(
				converter.ConvertFromTargetType(
					"42",
					out int value));

			Assert.AreEqual(
				42,
				value);

			Assert.AreEqual(
				"42",
				medium.Value);
		}

		[Test]
		public void ConvertFromTargetType_NonGeneric_WritesToMediumThenDeserializes()
		{
			Assert.IsTrue(
				converter.ConvertFromTargetType(
					typeof(int),
					"42",
					out object valueObject));

			Assert.AreEqual(
				42,
				valueObject);
		}

		[Test]
		public void ConvertFromTargetType_MediumRejectsWrite_ReturnsFalseWithDefault()
		{
			medium.AcceptsWrites = false;

			Assert.IsFalse(
				converter.ConvertFromTargetType(
					"42",
					out int value));

			Assert.AreEqual(
				0,
				value);
		}

		[Test]
		public void ConvertFromTargetType_DeserializerFails_ReturnsFalseWithDefault()
		{
			serializer.DeserializeSucceeds = false;

			Assert.IsFalse(
				converter.ConvertFromTargetType(
					"42",
					out int value));

			Assert.AreEqual(
				0,
				value);
		}

		[Test]
		public void RoundTrip_Int_ToTargetType_And_Back_ReturnsOriginal()
		{
			Assert.IsTrue(
				converter.ConvertToTargetType(
					42,
					out string text));

			Assert.IsTrue(
				converter.ConvertFromTargetType(
					text,
					out int value));

			Assert.AreEqual(
				42,
				value);
		}
	}
}