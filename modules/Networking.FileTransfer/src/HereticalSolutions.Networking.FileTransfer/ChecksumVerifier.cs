using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Streaming whole-file checksum computation and verification (spec §2/S2, D6).
	/// MD5/SHA1/SHA256 via <see cref="System.Security.Cryptography"/>; the file is
	/// hashed incrementally — no whole-file buffering. Ported from the legacy
	/// module's ChecksumCalculator (which was correct), including the
	/// Convert.ToHexString fast path where available.
	/// </summary>
	public static class ChecksumVerifier
	{
		/// <summary>Streaming read buffer size (one small allocation per call).</summary>
		private const int ReadBufferSize = 128 * 1024;

		/// <summary>
		/// Computes the checksum of a file by streaming it in 128 KB blocks.
		/// Returns an empty string for <see cref="EChecksumType.None"/>.
		/// </summary>
		public static async Task<string> ComputeChecksumAsync(
			string filePath,
			EChecksumType checksumType,
			CancellationToken cancellationToken = default)
		{
			if (!File.Exists(filePath))
				throw new FileNotFoundException("File not found.", filePath);

			if (checksumType == EChecksumType.None)
				return string.Empty;

			using (var stream = new FileStream(
				filePath,
				FileMode.Open,
				FileAccess.Read,
				FileShare.Read,
				bufferSize: 4096,
				useAsync: true))
			{
				return await ComputeChecksumAsync(
					stream,
					checksumType,
					cancellationToken).ConfigureAwait(false);
			}
		}

		/// <summary>
		/// Computes the checksum of a stream by reading it incrementally from its
		/// current position to the end.
		/// </summary>
		public static async Task<string> ComputeChecksumAsync(
			Stream stream,
			EChecksumType checksumType,
			CancellationToken cancellationToken = default)
		{
			if (stream == null)
				throw new ArgumentNullException(nameof(stream));

			if (checksumType == EChecksumType.None)
				return string.Empty;

			using (HashAlgorithm hashAlgorithm = CreateHashAlgorithm(checksumType))
			{
				byte[] buffer = new byte[ReadBufferSize];

				int bytesRead;

				while ((bytesRead = await stream
					.ReadAsync(buffer, 0, buffer.Length, cancellationToken)
					.ConfigureAwait(false)) > 0)
				{
					hashAlgorithm.TransformBlock(buffer, 0, bytesRead, null, 0);
				}

				hashAlgorithm.TransformFinalBlock(Array.Empty<byte>(), 0, 0);

				return HashBytesToString(hashAlgorithm.Hash);
			}
		}

		/// <summary>
		/// Computes the checksum of an in-memory buffer. Empty data yields an
		/// empty string (no checksum to compare).
		/// </summary>
		public static string ComputeChecksum(
			byte[] data,
			EChecksumType checksumType)
		{
			if (data == null || data.Length == 0)
				return string.Empty;

			if (checksumType == EChecksumType.None)
				return string.Empty;

			using (HashAlgorithm hashAlgorithm = CreateHashAlgorithm(checksumType))
			{
				byte[] hashBytes = hashAlgorithm.ComputeHash(data);

				return HashBytesToString(hashBytes);
			}
		}

		/// <summary>
		/// Streams the file and compares its checksum against
		/// <paramref name="expectedChecksum"/> (case-insensitive hex). Always
		/// returns true for <see cref="EChecksumType.None"/> or an empty expected
		/// checksum (nothing to verify against).
		/// </summary>
		public static async Task<bool> VerifyFileAsync(
			string filePath,
			EChecksumType checksumType,
			string expectedChecksum,
			CancellationToken cancellationToken = default)
		{
			if (checksumType == EChecksumType.None
				|| string.IsNullOrEmpty(expectedChecksum))
			{
				return true;
			}

			string actual = await ComputeChecksumAsync(
				filePath,
				checksumType,
				cancellationToken).ConfigureAwait(false);

			return string.Equals(
				actual,
				expectedChecksum.Trim(),
				StringComparison.OrdinalIgnoreCase);
		}

		private static HashAlgorithm CreateHashAlgorithm(EChecksumType checksumType)
		{
			switch (checksumType)
			{
				case EChecksumType.Md5: return MD5.Create();
				case EChecksumType.Sha1: return SHA1.Create();
				case EChecksumType.Sha256: return SHA256.Create();
				default:
					throw new ArgumentOutOfRangeException(
						nameof(checksumType),
						checksumType,
						"Unsupported checksum type.");
			}
		}

		/// <summary>
		/// Converts hash bytes to a lowercase hex string.
		/// Uses Convert.ToHexString on .NET 5+ hosts for better performance.
		/// </summary>
		private static string HashBytesToString(byte[] hashBytes)
		{
#if NET5_0_OR_GREATER
			return Convert.ToHexString(hashBytes).ToLowerInvariant();
#else
			return BitConverter
				.ToString(hashBytes)
				.Replace("-", string.Empty)
				.ToLowerInvariant();
#endif
		}
	}
}
