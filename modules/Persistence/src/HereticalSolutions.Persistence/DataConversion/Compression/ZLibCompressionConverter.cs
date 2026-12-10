#if ZLIB_SUPPORT

using System;
using System.IO;

using HereticalSolutions.Logging;

using Ionic.Zlib;

using CompressionMode = Ionic.Zlib.CompressionMode;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// ZLib compression converter. Implements only
	/// <see cref="ACompressionConverter.Compress"/>/<see cref="ACompressionConverter.Decompress"/>;
	/// the base handles typed value ↔ byte[] and the 4-variant scaffolding.
	/// </summary>
	public partial class ZLibCompressionConverter
		: ACompressionConverter
	{
		public ZLibCompressionConverter(
			HereticalSolutions.TypeConversion.ITypeConverter<byte[]> byteArrayConverter,
			IDataConverter innerDataConverter,
			ILogger logger = null)
			: base(
				byteArrayConverter,
				innerDataConverter,
				logger)
		{
		}

		/// <inheritdoc/>
		protected override byte[] Compress(
			byte[] uncompressedBytes)
		{
			try
			{
				using (var compressedStream = new MemoryStream())
				{
					// Original size in the first 4 bytes
					compressedStream.Write(
						BitConverter.GetBytes(uncompressedBytes.Length), 0, 4);

					var codec = new ZlibCodec(CompressionMode.Compress);

					codec.InputBuffer = uncompressedBytes;
					codec.NextIn = 0;
					codec.AvailableBytesIn = uncompressedBytes.Length;

					var buffer = new byte[4096];
					codec.OutputBuffer = buffer;

					do
					{
						codec.NextOut = 0;
						codec.AvailableBytesOut = buffer.Length;

						var deflateStatus = codec.Deflate(
							codec.AvailableBytesIn == 0 ? FlushType.Finish : FlushType.None);

						if (deflateStatus != ZlibConstants.Z_OK
							&& deflateStatus != ZlibConstants.Z_STREAM_END)
						{
							throw new Exception($"ZLib compression error: {deflateStatus}");
						}

						if (codec.AvailableBytesOut != buffer.Length)
						{
							compressedStream.Write(
								buffer, 0, buffer.Length - codec.AvailableBytesOut);
						}
					}
					while (codec.AvailableBytesIn > 0 || codec.AvailableBytesOut == 0);

					return compressedStream.ToArray();
				}
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"ZLIB COMPRESSION FAILED: {exception.Message}");

				return null;
			}
		}

		/// <inheritdoc/>
		protected override byte[] Decompress(
			byte[] compressedBytes)
		{
			try
			{
				var originalSize = BitConverter.ToInt32(compressedBytes, 0);

				using (var decompressedStream = new MemoryStream())
				{
					var codec = new ZlibCodec(CompressionMode.Decompress);

					codec.InputBuffer = compressedBytes;
					codec.NextIn = 4; // skip the size header
					codec.AvailableBytesIn = compressedBytes.Length - 4;

					var buffer = new byte[4096];
					codec.OutputBuffer = buffer;

					int inflateStatus;

					do
					{
						codec.NextOut = 0;
						codec.AvailableBytesOut = buffer.Length;

						inflateStatus = codec.Inflate(FlushType.None);

						if (inflateStatus != ZlibConstants.Z_OK
							&& inflateStatus != ZlibConstants.Z_STREAM_END)
						{
							throw new Exception($"ZLib decompression error: {inflateStatus}");
						}

						if (codec.AvailableBytesOut != buffer.Length)
						{
							decompressedStream.Write(
								buffer, 0, buffer.Length - codec.AvailableBytesOut);
						}
					}
					while (inflateStatus == ZlibConstants.Z_OK && codec.AvailableBytesIn > 0);

					var result = decompressedStream.ToArray();

					if (result.Length != originalSize)
					{
						logger?
							.Prepare(GetType(), ESeverity.ERROR)
							.LogError(
								$"ZLIB DECOMPRESSED SIZE ({result.Length}) DOES NOT MATCH ORIGINAL ({originalSize})");

						return null;
					}

					return result;
				}
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"ZLIB DECOMPRESSION FAILED: {exception.Message}");

				return null;
			}
		}

		/// <inheritdoc/>
		public override string Describe()
		{
			return "ZLib";
		}
	}
}

#endif
