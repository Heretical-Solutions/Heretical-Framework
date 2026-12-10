using System;

using NUnit.Framework;

using FallbackGuardTestDoubles;

using HereticalSolutions.Persistence;
using HereticalSolutions.TypeConversion;

namespace FallbackGuardTestDoubles
{
	/// <summary>
	/// A non-sequential binary format for the guard tests. The landed formats
	/// that implement <see cref="IBinaryFormat"/> are sequential, so a
	/// caller-provided format (through <c>ToFormat</c>) is required to enter the
	/// <c>binary format → byte[]-incompatible medium</c> guard branch. It lives
	/// outside the <c>HereticalSolutions.Persistence</c> namespace on purpose:
	/// the capability-matrix guard reflects over every <see cref="IFormat"/> in
	/// that namespace, and this test double is not a shipped format. Only
	/// <see cref="IsSequential"/> is ever read; the other members are never called.
	/// </summary>
	public sealed class NonSequentialBinaryFormatStub
		: IFormatSerializer,
		  IBinaryFormat
	{
		public bool IsSequential => false;

		public bool CanHandleObjects => false;

		public bool CanHandleTypes => false;

		public bool CanHandleNull => false;

		public bool CanHandleCollections => false;

		public bool CanHandleDateTime => false;

		public bool Serialize<TValue>(
			FormatContext context,
			TValue value)
		{
			return false;
		}

		public bool Serialize(
			FormatContext context,
			Type valueType,
			object valueObject)
		{
			return false;
		}

		public bool Deserialize<TValue>(
			FormatContext context,
			out TValue value)
		{
			value = default;

			return false;
		}

		public bool Deserialize(
			FormatContext context,
			Type valueType,
			out object valueObject)
		{
			valueObject = default;

			return false;
		}

		public bool Populate<TValue>(
			FormatContext context,
			TValue value)
		{
			return false;
		}

		public bool Populate(
			FormatContext context,
			Type valueType,
			object valueObject)
		{
			return false;
		}
	}
}

namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Coverage for the format ↔ converter ↔ medium compatibility guard's
	/// fallback-converter suppression. <c>HasConverterOfType</c> matches a
	/// converter by its reflected type name, so these tests only pass when the
	/// guard looks up the fallback converters by their real names
	/// (<see cref="StringFallbackConverter"/> / <see cref="ByteArrayFallbackConverter"/>).
	/// Under an alias-spelled lookup key the guard never finds the fallback and
	/// throws unconditionally, so every test here that supplies a fallback fails
	/// against that pre-fix behaviour.
	/// </summary>
	[TestFixture]
	public class FallbackConverterGuardTests
		: APersistenceV3TestFixture
	{
		/// <summary>
		/// Minimal <see cref="ITypeConverter{TTarget}"/> stand-in: the guard only
		/// inspects the converter's type name at build time and never invokes it,
		/// so the conversion results are irrelevant to these tests.
		/// </summary>
		private sealed class StubTypeConverter<TTarget>
			: ITypeConverter<TTarget>
		{
			public bool ConvertFromTargetType<TValue>(
				TTarget source,
				out TValue value)
			{
				value = default;

				return false;
			}

			public bool ConvertFromTargetType(
				Type valueType,
				TTarget source,
				out object valueObject)
			{
				valueObject = default;

				return false;
			}

			public bool ConvertToTargetType<TValue>(
				TValue value,
				out TTarget result)
			{
				result = default;

				return false;
			}

			public bool ConvertToTargetType(
				Type valueType,
				object valueObject,
				out TTarget result)
			{
				result = default;

				return false;
			}
		}

		private HereticalSolutions.Persistence.XML.Factories.XMLPersistenceFactory BuildXmlFactory()
		{
			return new HereticalSolutions.Persistence.XML.Factories.XMLPersistenceFactory(
				loggerResolver: null);
		}

		[Test]
		public void StringFallback_Present_TextFormatOverByteMedium_DoesNotThrow()
		{
			// A string-producing (XML) format over a byte[]-only medium would be
			// incompatible, but a supplied StringFallbackConverter makes the pairing
			// legal — so Build must not throw.
			var serializer = BuildSerializer();

			var xmlFactory = BuildXmlFactory();

			Assert.DoesNotThrow(() =>
				serializer
					.New()
					.ToFormat(() => xmlFactory.BuildXMLSerializer())
					.AsMedium(() => persistenceFactory.BuildCachedBytesMedium())
					.WithStringFallback(
						persistenceFactory,
						new StubTypeConverter<string>())
					.Build(serializer));
		}

		[Test]
		public void StringFallback_Absent_TextFormatOverByteMedium_ThrowsIncompatible()
		{
			// Without the fallback the pairing is genuinely broken: the guard must
			// throw the documented diagnostic.
			var serializer = BuildSerializer();

			var xmlFactory = BuildXmlFactory();

			var exception = Assert.Throws<Exception>(() =>
				serializer
					.New()
					.ToFormat(() => xmlFactory.BuildXMLSerializer())
					.AsMedium(() => persistenceFactory.BuildCachedBytesMedium())
					.Build(serializer));

			StringAssert.Contains("INCOMPATIBLE FORMAT AND MEDIUM", exception.Message);

			StringAssert.Contains("does not accept strings", exception.Message);
		}

		[Test]
		public void ByteArrayFallback_Present_BinaryFormatOverStringMedium_DoesNotThrow()
		{
			// A non-sequential binary format over a string-only medium would be
			// incompatible, but a supplied ByteArrayFallbackConverter makes it legal.
			var serializer = BuildSerializer();

			Assert.DoesNotThrow(() =>
				serializer
					.New()
					.ToFormat(() => new NonSequentialBinaryFormatStub())
					.AsMedium(() => persistenceFactory.BuildCachedStringMedium())
					.WithByteArrayFallback(
						persistenceFactory,
						new StubTypeConverter<byte[]>())
					.Build(serializer));
		}

		[Test]
		public void ByteArrayFallback_Absent_BinaryFormatOverStringMedium_ThrowsIncompatible()
		{
			// Without the fallback the binary→string pairing is genuinely broken.
			var serializer = BuildSerializer();

			var exception = Assert.Throws<Exception>(() =>
				serializer
					.New()
					.ToFormat(() => new NonSequentialBinaryFormatStub())
					.AsMedium(() => persistenceFactory.BuildCachedStringMedium())
					.Build(serializer));

			StringAssert.Contains("INCOMPATIBLE FORMAT AND MEDIUM", exception.Message);

			StringAssert.Contains("does not accept byte[]", exception.Message);
		}

		[Test]
		public void StringFallback_NestedBehindWrapper_IsFoundByChainDescent()
		{
			// The fallback is not the chain head: a UTF-8 converter wraps it, so the
			// guard can only find the fallback by descending through
			// IDataConverterWrapper.Inner. A byte[]-only medium under the text format
			// still requires the fallback, and Build must not throw.
			var serializer = BuildSerializer();

			var xmlFactory = BuildXmlFactory();

			Assert.DoesNotThrow(() =>
				serializer
					.New()
					.ToFormat(() => xmlFactory.BuildXMLSerializer())
					.AsMedium(() => persistenceFactory.BuildCachedBytesMedium())
					.WithStringFallback(
						persistenceFactory,
						new StubTypeConverter<string>())
					.WithUtf8Encoding(persistenceFactory)
					.Build(serializer));
		}
	}
}
