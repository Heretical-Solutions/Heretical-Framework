#if LZ4_SUPPORT

using System;

using HereticalSolutions.Logging;

using K4os.Compression.LZ4;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// LZ4 compression converter. Implements only
	/// <see cref="ACompressionConverter.Compress"/>/<see cref="ACompressionConverter.Decompress"/>;
	/// the base handles typed value ↔ byte[] and the 4-variant scaffolding.
	/// </summary>
	public partial class LZ4CompressionConverter
		: ACompressionConverter
	{
		private readonly LZ4Level compressionLevel;

		public LZ4CompressionConverter(
			HereticalSolutions.TypeConversion.ITypeConverter<byte[]> byteArrayConverter,
			IDataConverter innerDataConverter,
			LZ4Level compressionLevel = LZ4Level.L00_FAST,
			ILogger logger = null)
			: base(
				byteArrayConverter,
				innerDataConverter,
				logger)
		{
			this.compressionLevel = compressionLevel;
		}

		/// <inheritdoc/>
		protected override byte[] Compress(
			byte[] uncompressedBytes)
		{
			var maxCompressedLength = LZ4Codec.MaximumOutputSize(uncompressedBytes.Length);

			var compressedData = new byte[4 + maxCompressedLength];

			// Original size in the first 4 bytes
			BitConverter.GetBytes(uncompressedBytes.Length).CopyTo(compressedData, 0);

			var compressedSize = LZ4Codec.Encode(
				uncompressedBytes,
				0,
				uncompressedBytes.Length,
				compressedData,
				4,
				maxCompressedLength,
				compressionLevel);

			if (compressedSize <= 0)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("LZ4 COMPRESSION FAILED");

				return null;
			}

			// Trim to actual size
			var result = new byte[4 + compressedSize];

			Buffer.BlockCopy(compressedData, 0, result, 0, result.Length);

			return result;
		}

		/// <inheritdoc/>
		protected override byte[] Decompress(
			byte[] compressedBytes)
		{
			var originalSize = BitConverter.ToInt32(compressedBytes, 0);

			var decompressedData = new byte[originalSize];

			var actualSize = LZ4Codec.Decode(
				compressedBytes,
				4,
				compressedBytes.Length - 4,
				decompressedData,
				0,
				decompressedData.Length);

			if (actualSize != originalSize)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"LZ4 DECOMPRESSED SIZE ({actualSize}) DOES NOT MATCH ORIGINAL ({originalSize})");

				return null;
			}

			return decompressedData;
		}

		/// <inheritdoc/>
		public override string Describe()
		{
			return $"LZ4(level={compressionLevel})";
		}
	}
}

#endif
