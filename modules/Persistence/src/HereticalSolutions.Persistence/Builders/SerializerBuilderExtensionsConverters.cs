using HereticalSolutions.Persistence.Builders;
using HereticalSolutions.Persistence.Factories;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Builder extensions for the data converters.
	/// </summary>
	public static class SerializerBuilderExtensionsConverters
	{
		/// <summary>Adds a string-fallback converter (medium wants string, value is another type).</summary>
		public static ISerializationCommandBuilder WithStringFallback(
			this ISerializationCommandBuilder builder,
			PersistenceFactory persistenceFactory,
			HereticalSolutions.TypeConversion.ITypeConverter<string> stringConverter)
		{
			return builder.WithDataConverter(
				inner => persistenceFactory.BuildStringFallbackConverter(
					stringConverter,
					inner));
		}

		/// <summary>Adds a byte[]-fallback converter (medium wants byte[], value is another type).</summary>
		public static ISerializationCommandBuilder WithByteArrayFallback(
			this ISerializationCommandBuilder builder,
			PersistenceFactory persistenceFactory,
			HereticalSolutions.TypeConversion.ITypeConverter<byte[]> byteArrayConverter)
		{
			return builder.WithDataConverter(
				inner => persistenceFactory.BuildByteArrayFallbackConverter(
					byteArrayConverter,
					inner));
		}

		/// <summary>Adds a Base64 converter (byte[] ↔ string).</summary>
		public static ISerializationCommandBuilder WithBase64(
			this ISerializationCommandBuilder builder,
			PersistenceFactory persistenceFactory)
		{
			return builder.WithDataConverter(
				inner => persistenceFactory.BuildBase64Converter(inner));
		}

		/// <summary>Adds a UTF-8 encoding converter (string ↔ byte[]).</summary>
		public static ISerializationCommandBuilder WithUtf8Encoding(
			this ISerializationCommandBuilder builder,
			PersistenceFactory persistenceFactory)
		{
			return builder.WithDataConverter(
				inner => persistenceFactory.BuildUtf8EncodingConverter(inner));
		}

#if LZ4_SUPPORT
		/// <summary>Adds an LZ4 compression converter.</summary>
		public static ISerializationCommandBuilder WithLZ4Compression(
			this ISerializationCommandBuilder builder,
			PersistenceFactory persistenceFactory,
			HereticalSolutions.TypeConversion.ITypeConverter<byte[]> byteArrayConverter,
			K4os.Compression.LZ4.LZ4Level compressionLevel = K4os.Compression.LZ4.LZ4Level.L00_FAST)
		{
			return builder.WithDataConverter(
				inner => persistenceFactory.BuildLZ4CompressionConverter(
					byteArrayConverter,
					inner,
					compressionLevel));
		}
#endif

#if ZLIB_SUPPORT
		/// <summary>Adds a ZLib compression converter.</summary>
		public static ISerializationCommandBuilder WithZLibCompression(
			this ISerializationCommandBuilder builder,
			PersistenceFactory persistenceFactory,
			HereticalSolutions.TypeConversion.ITypeConverter<byte[]> byteArrayConverter)
		{
			return builder.WithDataConverter(
				inner => persistenceFactory.BuildZLibCompressionConverter(
					byteArrayConverter,
					inner));
		}
#endif

#if AES_SUPPORT
		/// <summary>Adds an AES encryption converter.</summary>
		public static ISerializationCommandBuilder WithAesEncryption(
			this ISerializationCommandBuilder builder,
			PersistenceFactory persistenceFactory,
			byte[] key)
		{
			return builder.WithDataConverter(
				inner => persistenceFactory.BuildAesEncryptionConverter(
					key,
					inner));
		}
#endif

#if RSA_SUPPORT
		/// <summary>Adds an RSA encryption converter.</summary>
		public static ISerializationCommandBuilder WithRsaEncryption(
			this ISerializationCommandBuilder builder,
			PersistenceFactory persistenceFactory,
			System.Security.Cryptography.RSA publicKeyRsa,
			System.Security.Cryptography.RSA privateKeyRsa)
		{
			return builder.WithDataConverter(
				inner => persistenceFactory.BuildRsaEncryptionConverter(
					publicKeyRsa,
					privateKeyRsa,
					inner));
		}
#endif
	}
}
