using System.Text;

using NUnit.Framework;

namespace HereticalSolutions.TypeConversion.Tests
{
	[TestFixture]
	public class StringConverterTests
	{
		private TestLogger logger;

		private TestJSONifier jsonifier;

		private StringConverter converter;

		[SetUp]
		public void SetUp()
		{
			logger = new TestLogger();

			jsonifier = new TestJSONifier();

			converter = new StringConverter(
				jsonifier,
				logger);
		}

		[Test]
		public void ConvertFromTargetType_String_ReturnsSameString()
		{
			Assert.IsTrue(
				converter.ConvertFromTargetType(
					"42",
					out string value));

			Assert.AreEqual(
				"42",
				value);
		}

		[Test]
		public void ConvertFromTargetType_String_Null_ThrowsInvalidCast()
		{
			// Pinned behavior: the 'is' pattern never matches null, so a null
			// source on the string-target path throws instead of returning false.
			Assert.Throws<
				System.InvalidCastException>(
				() => converter.ConvertFromTargetType<string>(
					null,
					out _));
		}

		[Test]
		public void ConvertFromTargetType_ByteArray_ReturnsUtf8Bytes()
		{
			Assert.IsTrue(
				converter.ConvertFromTargetType(
					"abc",
					out byte[] value));

			Assert.AreEqual(
				Encoding.UTF8.GetBytes(
					"abc"),
				value);
		}

		[Test]
		public void ConvertFromTargetType_Int_ReturnsConvertedValue()
		{
			Assert.IsTrue(
				converter.ConvertFromTargetType(
					"42",
					out int value));

			Assert.AreEqual(
				42,
				value);
		}

		[Test]
		public void ConvertFromTargetType_Bool_ReturnsConvertedValue()
		{
			Assert.IsTrue(
				converter.ConvertFromTargetType(
					"true",
					out bool value));

			Assert.IsTrue(
				value);
		}

		[Test]
		public void ConvertFromTargetType_NonPrimitive_WithJsonifier_ReturnsConvertedValue()
		{
			var payload = new TestPayload
			{
				Value = 7
			};

			jsonifier.TryFromSucceeds = true;
			jsonifier.TryFromValue = payload;

			Assert.IsTrue(
				converter.ConvertFromTargetType(
					"{\"Value\": 7}",
					out TestPayload value));

			Assert.AreSame(
				payload,
				value);

			Assert.AreEqual(
				"{\"Value\": 7}",
				jsonifier.LastJSON);
		}

		[Test]
		public void ConvertFromTargetType_NonPrimitive_WithoutJsonifier_ReturnsFalseAndLogs()
		{
			var bareConverter = new StringConverter(
				jsonifier: null,
				logger);

			Assert.IsFalse(
				bareConverter.ConvertFromTargetType(
					"{\"Value\": 7}",
					out TestPayload value));

			Assert.IsNull(
				value);

			CollectionAssert.Contains(
				logger.Statement.Errors,
				"UNSUPPORTED TYPE: TestPayload");
		}

		[Test]
		public void ConvertFromTargetType_NonPrimitive_JsonifierFails_ReturnsFalseAndLogs()
		{
			jsonifier.TryFromSucceeds = false;

			Assert.IsFalse(
				converter.ConvertFromTargetType(
					"not json",
					out TestPayload value));

			Assert.IsNull(
				value);

			CollectionAssert.Contains(
				logger.Statement.Errors,
				"UNSUPPORTED TYPE: TestPayload");
		}

		[Test]
		public void ConvertFromTargetType_Typed_UsesTypedOverload()
		{
			var payload = new TestPayload
			{
				Value = 9
			};

			jsonifier.TryFromSucceeds = true;
			jsonifier.TryFromValue = payload;

			Assert.IsTrue(
				converter.ConvertFromTargetType<TestPayload>(
					"{\"Value\": 9}",
					out TestPayload value));

			Assert.AreSame(
				payload,
				value);
		}

		[Test]
		public void ConvertFromTargetType_NonGeneric_String_ReturnsSameString()
		{
			Assert.IsTrue(
				converter.ConvertFromTargetType(
					typeof(string),
					"42",
					out object valueObject));

			Assert.AreEqual(
				"42",
				valueObject);
		}

		[Test]
		public void ConvertFromTargetType_NonGeneric_Int_ReturnsConvertedValue()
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
		public void ConvertFromTargetType_NonGeneric_NonPrimitive_UsesJsonifierWithType()
		{
			var payload = new TestPayload
			{
				Value = 3
			};

			jsonifier.TryFromSucceeds = true;
			jsonifier.TryFromValue = payload;

			Assert.IsTrue(
				converter.ConvertFromTargetType(
					typeof(TestPayload),
					"{\"Value\": 3}",
					out object valueObject));

			Assert.AreSame(
				payload,
				valueObject);

			Assert.AreEqual(
				typeof(TestPayload),
				jsonifier.LastType);
		}

		[Test]
		public void ConvertToTargetType_String_ReturnsSameString()
		{
			Assert.IsTrue(
				converter.ConvertToTargetType(
					"42",
					out string value));

			Assert.AreEqual(
				"42",
				value);
		}

		[Test]
		public void ConvertToTargetType_ByteArray_ReturnsUtf8String()
		{
			Assert.IsTrue(
				converter.ConvertToTargetType(
					Encoding.UTF8.GetBytes(
						"abc"),
					out string value));

			Assert.AreEqual(
				"abc",
				value);
		}

		[Test]
		public void ConvertToTargetType_Int_ReturnsString()
		{
			Assert.IsTrue(
				converter.ConvertToTargetType(
					42,
					out string value));

			Assert.AreEqual(
				"42",
				value);
		}

		[Test]
		public void ConvertToTargetType_NonPrimitive_WithJsonifier_ReturnsJson()
		{
			jsonifier.ToJSONResult = "{\"Value\": 7}";

			Assert.IsTrue(
				converter.ConvertToTargetType(
					new TestPayload
					{
						Value = 7
					},
					out string value));

			Assert.AreEqual(
				"{\"Value\": 7}",
				value);

			Assert.AreEqual(
				1,
				jsonifier.ToJSONCalls);
		}

		[Test]
		public void ConvertToTargetType_NonPrimitive_JsonifierReturnsEmpty_ReturnsFalseAndLogs()
		{
			jsonifier.ToJSONResult = string.Empty;

			Assert.IsFalse(
				converter.ConvertToTargetType(
					new TestPayload(),
					out string value));

			Assert.IsNull(
				value);

			CollectionAssert.Contains(
				logger.Statement.Errors,
				"UNSUPPORTED TYPE: TestPayload");
		}

		[Test]
		public void ConvertToTargetType_NonPrimitive_WithoutJsonifier_ReturnsFalseAndLogs()
		{
			var bareConverter = new StringConverter(
				jsonifier: null,
				logger);

			Assert.IsFalse(
				bareConverter.ConvertToTargetType(
					new TestPayload(),
					out string value));

			Assert.IsNull(
				value);

			CollectionAssert.Contains(
				logger.Statement.Errors,
				"UNSUPPORTED TYPE: TestPayload");
		}

		[Test]
		public void ConvertToTargetType_NonGeneric_String_ReturnsSameString()
		{
			Assert.IsTrue(
				converter.ConvertToTargetType(
					typeof(string),
					"42",
					out string value));

			Assert.AreEqual(
				"42",
				value);
		}

		[Test]
		public void ConvertToTargetType_NonGeneric_Int_ReturnsString()
		{
			Assert.IsTrue(
				converter.ConvertToTargetType(
					typeof(int),
					42,
					out string value));

			Assert.AreEqual(
				"42",
				value);
		}

		[Test]
		public void ConvertToTargetType_NonGeneric_NonPrimitive_UsesJsonifier()
		{
			jsonifier.ToJSONResult = "{\"Value\": 5}";

			Assert.IsTrue(
				converter.ConvertToTargetType(
					typeof(TestPayload),
					new TestPayload
					{
						Value = 5
					},
					out string value));

			Assert.AreEqual(
				"{\"Value\": 5}",
				value);
		}

		[Test]
		public void RoundTrip_Int_ToString_Int_ReturnsOriginal()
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