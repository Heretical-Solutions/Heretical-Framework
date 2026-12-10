using HereticalSolutions.TypeConversion.JSON;

using NUnit.Framework;

namespace HereticalSolutions.TypeConversion.Tests
{
	[TestFixture]
	public class JSONifierTests
	{
		private StubStringMedium medium;

		private StubSerializer serializer;

		private JSONifier jsonifier;

		[SetUp]
		public void SetUp()
		{
			medium = new StubStringMedium();

			serializer = new StubSerializer(
				medium);

			jsonifier = new JSONifier(
				serializer,
				medium);
		}

		[Test]
		public void ToJSON_SerializesThenReadsBackFromMedium()
		{
			string json = jsonifier.ToJSON(
				new TestPayload
				{
					Value = 7
				});

			Assert.AreEqual(
				medium.Value,
				json);

			Assert.IsNotNull(
				json);
		}

		[Test]
		public void ToJSON_SerializerFails_ReturnsEmpty()
		{
			serializer.SerializeSucceeds = false;

			Assert.AreEqual(
				string.Empty,
				jsonifier.ToJSON(
					new TestPayload()));
		}

		[Test]
		public void ToJSON_MediumReadFails_ReturnsEmpty()
		{
			medium.AcceptsReads = false;

			Assert.AreEqual(
				string.Empty,
				jsonifier.ToJSON(
					new TestPayload()));
		}

		[Test]
		public void TryFromJSON_Untyped_WritesToMediumThenDeserializes()
		{
			Assert.IsTrue(
				jsonifier.TryFromJSON(
					"{\"Value\": 7}",
					out object valueObject));

			Assert.AreEqual(
				"{\"Value\": 7}",
				valueObject as string);

			Assert.AreEqual(
				"{\"Value\": 7}",
				medium.Value);
		}

		[Test]
		public void TryFromJSON_Typed_WritesToMediumThenDeserializes()
		{
			Assert.IsTrue(
				jsonifier.TryFromJSON<string>(
					"{\"Value\": 7}",
					out string value));

			Assert.AreEqual(
				"{\"Value\": 7}",
				value);
		}

		[Test]
		public void TryFromJSON_WithType_WritesToMediumThenDeserializes()
		{
			Assert.IsTrue(
				jsonifier.TryFromJSON(
					"{\"Value\": 7}",
					typeof(string),
					out object valueObject));

			Assert.AreEqual(
				"{\"Value\": 7}",
				valueObject);
		}

		[Test]
		public void TryFromJSON_MediumRejectsWrite_ReturnsFalseWithDefault()
		{
			medium.AcceptsWrites = false;

			Assert.IsFalse(
				jsonifier.TryFromJSON(
					"{\"Value\": 7}",
					out object valueObject));

			Assert.IsNull(
				valueObject);
		}

		[Test]
		public void TryFromJSON_DeserializerFails_ReturnsFalseWithDefault()
		{
			serializer.DeserializeSucceeds = false;

			Assert.IsFalse(
				jsonifier.TryFromJSON<string>(
					"{\"Value\": 7}",
					out string value));

			Assert.IsNull(
				value);
		}

		[Test]
		public void RoundTrip_Untyped_ReturnsOriginalText()
		{
			Assert.IsTrue(
				jsonifier.TryFromJSON(
					"payload",
					out object written));

			Assert.IsTrue(
				serializer.Serialize(
					typeof(string),
					written));

			Assert.AreEqual(
				"payload",
				jsonifier.ToJSON(
					written));
		}
	}
}