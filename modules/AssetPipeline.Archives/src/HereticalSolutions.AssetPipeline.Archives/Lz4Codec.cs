using System;

using K4os.Compression.LZ4;

namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// LZ4 block codec over K4os.Compression.LZ4 (block level, no frame headers, so
	/// blocks stay independently decompressible). Compiled unconditionally — this
	/// module declares the K4os.Compression.LZ4 package dependency, so the codec is
	/// always available; a consumer who does not want LZ4 simply does not select it.
	/// </summary>
	public sealed class Lz4Codec : IArchiveCodec
	{
		/// <inheritdoc/>
		public ArchiveCodecId Id
		{
			get { return ArchiveCodecId.Lz4; }
		}

		/// <inheritdoc/>
		public int Compress(byte[] source, int sourceOffset, int sourceCount, byte[] destination)
		{
			// Block-level codec API (raw LZ4 blocks, no Pickler frame headers —
			// blocks must stay independently decompressible).
			int written = LZ4Codec.Encode(
				source,
				sourceOffset,
				sourceCount,
				destination,
				0,
				destination.Length,
				LZ4Level.L00_FAST);

			if (written < 0)
			{
				throw new ArchiveFormatException(
					"LZ4 block compression failed (destination too small).");
			}

			return written;
		}

		/// <inheritdoc/>
		public int Decompress(byte[] source, int sourceOffset, int sourceCount, byte[] destination, int decompressedCount)
		{
			int written = LZ4Codec.Decode(
				source,
				sourceOffset,
				sourceCount,
				destination,
				0,
				decompressedCount);

			if (written != decompressedCount)
			{
				throw new ArchiveFormatException(string.Format(
					"LZ4 block decompressed to {0} bytes, expected {1}.",
					written,
					decompressedCount));
			}

			return written;
		}
	}
}
