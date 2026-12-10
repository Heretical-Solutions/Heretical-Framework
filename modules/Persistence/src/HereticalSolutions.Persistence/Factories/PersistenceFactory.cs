using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;
using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;

// Type aliases shorten the fully qualified references used throughout this file.
#if LZ4_SUPPORT
#endif
#if ZLIB_SUPPORT
#endif
#if AES_SUPPORT
#endif
#if RSA_SUPPORT
#endif

namespace HereticalSolutions.Persistence.Factories
{
	/// <summary>
	/// Factory for the persistence core runtime. Concrete build methods only —
	/// no generic NotImplementedException stubs.
	/// </summary>
	public class PersistenceFactory
		: ISerializationCommandFactory
	{
		private readonly RepositoryFactory repositoryFactory;

		private readonly ILoggerResolver loggerResolver;

		public PersistenceFactory(
			RepositoryFactory repositoryFactory,
			ILoggerResolver loggerResolver = null)
		{
			this.repositoryFactory = repositoryFactory;

			this.loggerResolver = loggerResolver;
		}

		#region ISerializationCommandFactory (explicit: public methods keep their concrete returns)

		IFormatSerializer ISerializationCommandFactory.BuildRawObjectSerializer()
			=> BuildRawObjectSerializer();

		IFormatSerializer ISerializationCommandFactory.BuildSequentialBinaryFormatSerializer()
			=> BuildSequentialBinaryFormatSerializer();

		ISerializationMedium ISerializationCommandFactory.BuildMemoryStreamMedium()
			=> BuildMemoryStreamMedium();

		ISerializationMedium ISerializationCommandFactory.BuildCachedStringMedium()
			=> BuildCachedStringMedium();

		ISerializationMedium ISerializationCommandFactory.BuildCachedBytesMedium()
			=> BuildCachedBytesMedium();

		ISerializationMedium ISerializationCommandFactory.BuildTextFileMedium(
			string fullPath)
			=> BuildTextFileMedium(fullPath);

		ISerializationMedium ISerializationCommandFactory.BuildBinaryFileMedium(
			string fullPath)
			=> BuildBinaryFileMedium(fullPath);

		ISerializationMedium ISerializationCommandFactory.BuildStringMedium(
			Func<string> valueGetter,
			Action<string> valueSetter)
			=> BuildStringMedium(valueGetter, valueSetter);

		IDataConverter ISerializationCommandFactory.BuildMediumFacade()
			=> BuildMediumFacade();

		ISerializationVisitor ISerializationCommandFactory.BuildRootSerializerVisitor()
			=> BuildRootSerializerVisitor();

		#endregion

		#region Type resolution

		/// <summary>Builds the type resolver with built-in aliases registered.</summary>
		public TypeResolver BuildTypeResolver()
		{
			return new TypeResolver(
				loggerResolver?.GetLogger<TypeResolver>());
		}

		#endregion

		#region Visitors

		/// <summary>
		/// Builds the root visitor chain: visitable self-dispatch → type visitor →
		/// embedding visitor (nullable) → default visitor.
		/// </summary>
		public HereticalSolutions.Persistence.Visitors.RootSerializerVisitor BuildRootSerializerVisitor()
		{
			return new HereticalSolutions.Persistence.Visitors.RootSerializerVisitor(
				BuildDefaultTypeVisitor(),
				embeddingVisitor: null, // HereticalSolutions.Persistence.Visitors.EmbeddingVisitor wired by Stage 3 onboarding
				defaultVisitor: BuildDefaultVisitor(),
				logger: loggerResolver?.GetLogger<HereticalSolutions.Persistence.Visitors.RootSerializerVisitor>());
		}

		/// <summary>Builds the type-dispatch visitor with the default registrations.</summary>
		public HereticalSolutions.Persistence.Visitors.TypeVisitor BuildDefaultTypeVisitor()
		{
			var typeResolver = BuildTypeResolver();

			var repository = repositoryFactory
				.BuildDictionaryRepository<Type, ISerializationVisitor>();

			// Type itself
			repository.Add(
				typeof(Type),
				BuildTypeResolverVisitor(typeResolver));

			// Collections
			var dictionaryVisitor = BuildDictionaryVisitor(typeResolver);

			repository.Add(
				typeof(Dictionary<,>),
				dictionaryVisitor);

			repository.Add(
				typeof(IDictionary<,>),
				dictionaryVisitor);

			repository.Add(
				typeof(Array),
				BuildArrayVisitor(typeResolver));

			repository.Add(
				typeof(List<>),
				BuildCollectionVisitor(typeResolver));

			repository.Add(
				typeof(ICollection<>),
				BuildCollectionVisitor(typeResolver));

			return new HereticalSolutions.Persistence.Visitors.TypeVisitor(
				repository,
				loggerResolver?.GetLogger<HereticalSolutions.Persistence.Visitors.TypeVisitor>());
		}

		/// <summary>Builds the default (format-delegating) visitor.</summary>
		public HereticalSolutions.Persistence.Visitors.DefaultVisitor BuildDefaultVisitor()
		{
			return new HereticalSolutions.Persistence.Visitors.DefaultVisitor(
				loggerResolver?.GetLogger<HereticalSolutions.Persistence.Visitors.DefaultVisitor>());
		}

		/// <summary>Builds the type-resolver visitor (typeof(Type) ↔ string).</summary>
		public HereticalSolutions.Persistence.Visitors.TypeResolverVisitor BuildTypeResolverVisitor(
			ITypeResolver typeResolver)
		{
			return new HereticalSolutions.Persistence.Visitors.TypeResolverVisitor(
				typeResolver,
				loggerResolver?.GetLogger<HereticalSolutions.Persistence.Visitors.TypeResolverVisitor>());
		}

		/// <summary>Builds the dictionary visitor.</summary>
		public HereticalSolutions.Persistence.Visitors.DictionaryVisitor BuildDictionaryVisitor(
			ITypeResolver typeResolver)
		{
			return new HereticalSolutions.Persistence.Visitors.DictionaryVisitor(
				typeResolver,
				loggerResolver?.GetLogger<HereticalSolutions.Persistence.Visitors.DictionaryVisitor>());
		}

		/// <summary>Builds the array visitor.</summary>
		public HereticalSolutions.Persistence.Visitors.ArrayVisitor BuildArrayVisitor(
			ITypeResolver typeResolver)
		{
			return new HereticalSolutions.Persistence.Visitors.ArrayVisitor(
				typeResolver,
				loggerResolver?.GetLogger<HereticalSolutions.Persistence.Visitors.ArrayVisitor>());
		}

		/// <summary>Builds the collection visitor.</summary>
		public HereticalSolutions.Persistence.Visitors.CollectionVisitor BuildCollectionVisitor(
			ITypeResolver typeResolver)
		{
			return new HereticalSolutions.Persistence.Visitors.CollectionVisitor(
				typeResolver,
				loggerResolver?.GetLogger<HereticalSolutions.Persistence.Visitors.CollectionVisitor>());
		}

		#endregion

		#region Formats

		/// <summary>Builds the Raw passthrough format.</summary>
		public RawObjectSerializer BuildRawObjectSerializer()
		{
			return new RawObjectSerializer(
				loggerResolver?.GetLogger<RawObjectSerializer>());
		}

		/// <summary>Builds the sequential binary format.</summary>
		public SequentialBinaryFormatSerializer BuildSequentialBinaryFormatSerializer()
		{
			return new SequentialBinaryFormatSerializer(
				loggerResolver?.GetLogger<SequentialBinaryFormatSerializer>());
		}

		#endregion

		#region Data converters

		/// <summary>Builds the default pass-through converter (medium facade).</summary>
		public MediumFacade BuildMediumFacade()
		{
			return new MediumFacade(
				loggerResolver?.GetLogger<MediumFacade>());
		}

		/// <summary>Builds a string fallback converter wrapping the given inner converter.</summary>
		public StringFallbackConverter BuildStringFallbackConverter(
			HereticalSolutions.TypeConversion.ITypeConverter<string> stringConverter,
			IDataConverter innerDataConverter)
		{
			return new StringFallbackConverter(
				stringConverter,
				innerDataConverter,
				loggerResolver?.GetLogger<StringFallbackConverter>());
		}

		/// <summary>Builds a byte[] fallback converter wrapping the given inner converter.</summary>
		public ByteArrayFallbackConverter BuildByteArrayFallbackConverter(
			HereticalSolutions.TypeConversion.ITypeConverter<byte[]> byteArrayConverter,
			IDataConverter innerDataConverter)
		{
			return new ByteArrayFallbackConverter(
				byteArrayConverter,
				innerDataConverter,
				loggerResolver?.GetLogger<ByteArrayFallbackConverter>());
		}

		/// <summary>Builds a Base64 converter wrapping the given inner converter.</summary>
		public Base64Converter BuildBase64Converter(
			IDataConverter innerDataConverter)
		{
			return new Base64Converter(
				innerDataConverter,
				loggerResolver?.GetLogger<Base64Converter>());
		}

		/// <summary>Builds a UTF-8 encoding converter wrapping the given inner converter.</summary>
		public Utf8EncodingConverter BuildUtf8EncodingConverter(
			IDataConverter innerDataConverter)
		{
			return new Utf8EncodingConverter(
				innerDataConverter,
				loggerResolver?.GetLogger<Utf8EncodingConverter>());
		}

#if LZ4_SUPPORT
		/// <summary>Builds an LZ4 compression converter wrapping the given inner converter.</summary>
		public LZ4CompressionConverter BuildLZ4CompressionConverter(
			HereticalSolutions.TypeConversion.ITypeConverter<byte[]> byteArrayConverter,
			IDataConverter innerDataConverter,
			K4os.Compression.LZ4.LZ4Level compressionLevel = K4os.Compression.LZ4.LZ4Level.L00_FAST)
		{
			return new LZ4CompressionConverter(
				byteArrayConverter,
				innerDataConverter,
				compressionLevel,
				loggerResolver?.GetLogger<LZ4CompressionConverter>());
		}
#endif

#if ZLIB_SUPPORT
		/// <summary>Builds a ZLib compression converter wrapping the given inner converter.</summary>
		public ZLibCompressionConverter BuildZLibCompressionConverter(
			HereticalSolutions.TypeConversion.ITypeConverter<byte[]> byteArrayConverter,
			IDataConverter innerDataConverter)
		{
			return new ZLibCompressionConverter(
				byteArrayConverter,
				innerDataConverter,
				loggerResolver?.GetLogger<ZLibCompressionConverter>());
		}
#endif

#if AES_SUPPORT
		/// <summary>Builds an AES encryption converter wrapping the given inner converter.</summary>
		public AesEncryptionConverter BuildAesEncryptionConverter(
			byte[] key,
			IDataConverter innerDataConverter)
		{
			return new AesEncryptionConverter(
				key,
				innerDataConverter,
				loggerResolver?.GetLogger<AesEncryptionConverter>());
		}
#endif

#if RSA_SUPPORT
		/// <summary>Builds an RSA encryption converter wrapping the given inner converter.</summary>
		public RsaEncryptionConverter BuildRsaEncryptionConverter(
			System.Security.Cryptography.RSA publicKeyRsa,
			System.Security.Cryptography.RSA privateKeyRsa,
			IDataConverter innerDataConverter)
		{
			return new RsaEncryptionConverter(
				publicKeyRsa,
				privateKeyRsa,
				innerDataConverter,
				loggerResolver?.GetLogger<RsaEncryptionConverter>());
		}
#endif

		#endregion

		#region Mediums

		/// <summary>Builds a string-variable medium.</summary>
		public StringMedium BuildStringMedium(
			Func<string> valueGetter,
			Action<string> valueSetter)
		{
			return new StringMedium(
				valueGetter,
				valueSetter,
				loggerResolver?.GetLogger<StringMedium>());
		}

		/// <summary>Builds a cached string medium.</summary>
		public CachedStringMedium BuildCachedStringMedium()
		{
			return new CachedStringMedium(
				loggerResolver?.GetLogger<CachedStringMedium>());
		}

		/// <summary>Builds a cached byte[] medium.</summary>
		public CachedBytesMedium BuildCachedBytesMedium()
		{
			return new CachedBytesMedium(
				loggerResolver?.GetLogger<CachedBytesMedium>());
		}

		/// <summary>Builds a text file medium at the given path.</summary>
		public TextFileMedium BuildTextFileMedium(
			string fullPath)
		{
			return new TextFileMedium(
				fullPath,
				loggerResolver?.GetLogger<TextFileMedium>());
		}

		/// <summary>Builds a binary file medium at the given path.</summary>
		public BinaryFileMedium BuildBinaryFileMedium(
			string fullPath)
		{
			return new BinaryFileMedium(
				fullPath,
				loggerResolver?.GetLogger<BinaryFileMedium>());
		}

		/// <summary>Builds a memory stream medium.</summary>
		public MemoryStreamMedium BuildMemoryStreamMedium()
		{
			return new MemoryStreamMedium(
				loggerResolver?.GetLogger<MemoryStreamMedium>());
		}

		/// <summary>Builds a file stream medium at the given path.</summary>
		public FileStreamMedium BuildFileStreamMedium(
			string fullPath,
			bool flushAutomatically = true)
		{
			return new FileStreamMedium(
				fullPath,
				loggerResolver?.GetLogger<FileStreamMedium>(),
				flushAutomatically);
		}

		/// <summary>Builds an isolated storage medium at the given path.</summary>
		public IsolatedStorageMedium BuildIsolatedStorageMedium(
			string fullPath,
			bool flushAutomatically = true)
		{
			return new IsolatedStorageMedium(
				fullPath,
				loggerResolver?.GetLogger<IsolatedStorageMedium>(),
				flushAutomatically);
		}

		#endregion

		#region Builder + serializer

		/// <summary>Builds a fluent command builder.</summary>
		public HereticalSolutions.Persistence.Builders.SerializationCommandBuilder BuildSerializerBuilder()
		{
			return new HereticalSolutions.Persistence.Builders.SerializationCommandBuilder(
				this,
				loggerResolver?.GetLogger<HereticalSolutions.Persistence.Builders.SerializationCommandBuilder>());
		}

		/// <summary>Builds a serializer with an empty command stack.</summary>
		public Serializer BuildSerializer()
		{
			return new Serializer(
				new Stack<ISerializationCommand>(),
				BuildSerializerBuilder(),
				loggerResolver?.GetLogger<Serializer>());
		}

		/// <summary>Builds a thread-safe serializer wrapper (all 4 interfaces).</summary>
		public ConcurrentSerializer BuildConcurrentSerializer()
		{
			return new ConcurrentSerializer(
				BuildSerializer(),
				new System.Threading.SemaphoreSlim(1, 1));
		}

		#endregion
	}
}
