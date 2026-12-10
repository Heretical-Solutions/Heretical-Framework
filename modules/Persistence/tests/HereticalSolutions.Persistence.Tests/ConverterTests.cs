using System;

using System.Collections.Generic;

using NUnit.Framework;


namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Data-converter tests: string-fallback conversion through the product
	/// StringConverter, Base64 and UTF-8 round-trips through the cached
	/// mediums, and converter-chain self-description.
	/// </summary>
	[TestFixture]
	public class ConverterTests
		: APersistenceV3TestFixture
	{
		[Test]
		public void StringFallback_ConvertsNonString_ToStringMedium()
		{
			// An int value into a string medium via the string fallback converter.
			// The framework's StringConverter handles primitives natively
			// (Convert.ChangeType) — no JSON dependency needed for primitives.
			var stringConverter = new HereticalSolutions.TypeConversion.StringConverter(
				jsonifier: null,
				logger: null);

			var medium = persistenceFactory.BuildCachedStringMedium();

			var inner = persistenceFactory.BuildMediumFacade();

			var fallback = persistenceFactory.BuildStringFallbackConverter(
				stringConverter,
				inner);

			var context = new DataConversionContext(
				medium,
				null);

			// Write an int as a string
			Assert.IsTrue(fallback.ConvertAndWrite<int>(
				context,
				42));

			// The medium holds the string form
			Assert.AreEqual("42", medium.Value);

			// Read it back
			Assert.IsTrue(fallback.ReadAndConvert<int>(
				context,
				out var readBack));

			Assert.AreEqual(42, readBack);
		}

		[Test]
		public void Base64_RoundTrips_ThroughStringMedium()
		{
			var medium = persistenceFactory.BuildCachedStringMedium();

			var inner = persistenceFactory.BuildMediumFacade();

			var base64 = persistenceFactory.BuildBase64Converter(inner);

			var context = new DataConversionContext(
				medium,
				null);

			var bytes = new byte[] { 10, 20, 30, 40 };

			Assert.IsTrue(base64.ConvertAndWrite<byte[]>(
				context,
				bytes));

			// The medium holds the Base64 string
			Assert.AreEqual(
				Convert.ToBase64String(bytes),
				medium.Value);

			Assert.IsTrue(base64.ReadAndConvert<byte[]>(
				context,
				out var readBack));

			Assert.AreEqual(bytes, readBack);
		}

		[Test]
		public void Utf8Encoding_RoundTrips_ThroughBytesMedium()
		{
			var medium = persistenceFactory.BuildCachedBytesMedium();

			var inner = persistenceFactory.BuildMediumFacade();

			var utf8 = persistenceFactory.BuildUtf8EncodingConverter(inner);

			var context = new DataConversionContext(
				medium,
				null);

			var text = "hello world";

			Assert.IsTrue(utf8.ConvertAndWrite<string>(
				context,
				text));

			Assert.IsTrue(utf8.ReadAndConvert<string>(
				context,
				out var readBack));

			Assert.AreEqual(text, readBack);
		}

		[Test]
		public void ConverterChain_Describes_Itself()
		{
			// Every converter in the chain self-describes through the
			// descriptor contract as the builder walks it.
			var medium = persistenceFactory.BuildCachedStringMedium();

			var facade = persistenceFactory.BuildMediumFacade();

			var base64 = persistenceFactory.BuildBase64Converter(facade);

			var descriptors = new List<string>();

			IDataConverter current = base64;

			while (current != null)
			{
				if (current is IDataConverterDescriptor descriptor)
				{
					descriptors.Add(descriptor.Describe());
				}

				if (current is IDataConverterWrapper wrapper)
				{
					current = wrapper.Inner;
				}
				else
				{
					break;
				}
			}

			Assert.Contains("Base64", descriptors);

			Assert.Contains("MediumFacade (pass-through)", descriptors);
		}
	}
}