using System;

using HereticalSolutions.Logging;
using HereticalSolutions.Persistence.Codegen;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Compression converter base: subclasses implement only
	/// <see cref="Compress"/>/<see cref="Decompress"/>; the base handles typed
	/// value ↔ byte[] via the framework's
	/// <see cref="HereticalSolutions.TypeConversion.ITypeConverter{TTarget}"/>.
	/// The 4-variant scaffolding is codegen'd — this is where the
	/// 913×4 duplication is killed.
	/// </summary>
	[GenerateVariants(Family = "DataConverter", Async = true, Block = true, AsyncBlock = true)]
	public abstract partial class ACompressionConverter
		: IDataConverter,
		  IDataConverterDescriptor,
		  IDataConverterWrapper
	{
		private readonly TypeConversion.ITypeConverter<byte[]> byteArrayConverter;

		private readonly IDataConverter innerDataConverter;

		/// <summary>Logger for the subclass's compression primitives.</summary>
		protected readonly ILogger logger;

		protected ACompressionConverter(
			TypeConversion.ITypeConverter<byte[]> byteArrayConverter,
			IDataConverter innerDataConverter,
			ILogger logger)
		{
			this.byteArrayConverter = byteArrayConverter;

			this.innerDataConverter = innerDataConverter;

			this.logger = logger;
		}

		#region IDataConverter

		#region Read

		/// <inheritdoc/>
		public bool ReadAndConvert<TValue>(
			DataConversionContext context,
			out TValue value)
		{
			if (!innerDataConverter.ReadAndConvert<byte[]>(
				context,
				out var compressedBytes))
			{
				value = default;

				return false;
			}

			var decompressedBytes = Decompress(compressedBytes);

			if (decompressedBytes == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("DEcompression FAILED");

				value = default;

				return false;
			}

			return byteArrayConverter.ConvertFromTargetType<TValue>(
				decompressedBytes,
				out value);
		}

		/// <inheritdoc/>
		public bool ReadAndConvert(
			DataConversionContext context,
			Type valueType,
			out object valueObject)
		{
			if (!innerDataConverter.ReadAndConvert<byte[]>(
				context,
				out var compressedBytes))
			{
				valueObject = default;

				return false;
			}

			var decompressedBytes = Decompress(compressedBytes);

			if (decompressedBytes == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("DEcompression FAILED");

				valueObject = default;

				return false;
			}

			return byteArrayConverter.ConvertFromTargetType(
				valueType,
				decompressedBytes,
				out valueObject);
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public bool ConvertAndWrite<TValue>(
			DataConversionContext context,
			TValue value)
		{
			if (!byteArrayConverter.ConvertToTargetType<TValue>(
				value,
				out var uncompressedBytes))
			{
				return false;
			}

			var compressedBytes = Compress(uncompressedBytes);

			if (compressedBytes == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("COMPRESSION FAILED");

				return false;
			}

			return innerDataConverter.ConvertAndWrite<byte[]>(
				context,
				compressedBytes);
		}

		/// <inheritdoc/>
		public bool ConvertAndWrite(
			DataConversionContext context,
			Type valueType,
			object valueObject)
		{
			if (!byteArrayConverter.ConvertToTargetType(
				valueType,
				valueObject,
				out var uncompressedBytes))
			{
				return false;
			}

			var compressedBytes = Compress(uncompressedBytes);

			if (compressedBytes == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("COMPRESSION FAILED");

				return false;
			}

			return innerDataConverter.ConvertAndWrite<byte[]>(
				context,
				compressedBytes);
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public bool ConvertAndAppend<TValue>(
			DataConversionContext context,
			TValue value)
		{
			if (!byteArrayConverter.ConvertToTargetType<TValue>(
				value,
				out var uncompressedBytes))
			{
				return false;
			}

			var compressedBytes = Compress(uncompressedBytes);

			if (compressedBytes == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("COMPRESSION FAILED");

				return false;
			}

			return innerDataConverter.ConvertAndAppend<byte[]>(
				context,
				compressedBytes);
		}

		/// <inheritdoc/>
		public bool ConvertAndAppend(
			DataConversionContext context,
			Type valueType,
			object valueObject)
		{
			if (!byteArrayConverter.ConvertToTargetType(
				valueType,
				valueObject,
				out var uncompressedBytes))
			{
				return false;
			}

			var compressedBytes = Compress(uncompressedBytes);

			if (compressedBytes == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("COMPRESSION FAILED");

				return false;
			}

			return innerDataConverter.ConvertAndAppend<byte[]>(
				context,
				compressedBytes);
		}

		#endregion

		#endregion

		#region IDataConverterWrapper

		/// <inheritdoc/>
		public IDataConverter Inner => innerDataConverter;

		#endregion

		#region IDataConverterDescriptor

		/// <inheritdoc/>
		public bool AcceptsInput(Type type) => true;

		/// <inheritdoc/>
		public Type OutputType => typeof(byte[]);

		/// <inheritdoc/>
		public abstract string Describe();

		#endregion

		#region Compression primitives

		/// <summary>Compresses the input; null on failure (logged by subclass).</summary>
		protected abstract byte[] Compress(byte[] uncompressedBytes);

		/// <summary>Decompresses the input; null on failure (logged by subclass).</summary>
		protected abstract byte[] Decompress(byte[] compressedBytes);

		#endregion
	}
}
