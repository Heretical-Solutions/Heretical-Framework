using System;
using System.IO;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// Production archive over a local file: <c>Open</c> reads
	/// the header and directory eagerly and verifies the directory xxHash64;
	/// payload bytes are read on demand via ranged reads on a <see cref="FileStream"/>
	/// window. The data region is never loaded into memory.
	/// </summary>
	public sealed class FileArchive : IAssetArchive
	{
		private readonly Func<Stream> _openReadStream;
		private readonly ArchiveCodecRegistry _codecRegistry;

		private ArchiveInfo _info;
		private ArchiveManifest _manifest;

		private bool _disposed;

		/// <summary>
		/// Opens a file archive: reads and validates header + directory, verifies the
		/// directory checksum, builds manifest lookup indices.
		/// </summary>
		/// <param name="locator">Local filesystem locator.</param>
		/// <param name="codecRegistry">
		/// Codec registry used to resolve per-entry codec ids; null = default
		/// (None and Lz4).
		/// </param>
		/// <param name="openReadStream">
		/// Optional factory producing a readable, seekable stream over the archive
		/// bytes (defaults to a shared-access <see cref="FileStream"/> over
		/// <paramref name="locator"/>'s path). Used by tests to instrument reads.
		/// A fresh stream is created for the directory read and per payload stream.
		/// </param>
		public FileArchive(
			ArchiveLocator locator,
			ArchiveCodecRegistry codecRegistry = null,
			Func<Stream> openReadStream = null)
		{
			_codecRegistry = codecRegistry ?? ArchiveCodecRegistry.CreateDefault();

			_openReadStream = openReadStream ?? (() => new FileStream(
				locator.Path,
				FileMode.Open,
				FileAccess.Read,
				FileShare.Read,
				4096,
				FileOptions.RandomAccess));

			using (Stream stream = _openReadStream())
			{
				BinaryReader reader = new BinaryReader(stream, Encoding.UTF8, true);

				ArchiveHeader header = ArchiveDirectorySerializer.ReadHeader(reader);

				// ---- eager directory, verified ----

				if (header.DirectoryOffset < 0 || header.DirectoryLength < 0
					|| header.DirectoryOffset + header.DirectoryLength > stream.Length)
				{
					throw new ArchiveFormatException(string.Format(
						"Directory region [{0}, +{1}) lies outside the archive file ({2} bytes).",
						header.DirectoryOffset,
						header.DirectoryLength,
						stream.Length));
				}

				stream.Seek(header.DirectoryOffset, SeekOrigin.Begin);

				byte[] directoryBytes = new byte[header.DirectoryLength];

				int read = 0;

				while (read < directoryBytes.Length)
				{
					int chunk = stream.Read(directoryBytes, read, directoryBytes.Length - read);

					if (chunk <= 0)
						throw new ArchiveFormatException("Truncated archive directory.");

					read += chunk;
				}

				ulong directoryChecksum = XxHash64.Compute(directoryBytes);

				if (directoryChecksum != header.DirectoryChecksum)
				{
					throw new ArchiveChecksumException(
						"directory",
						header.DirectoryChecksum,
						directoryChecksum);
				}

				using (MemoryStream directoryStream = new MemoryStream(directoryBytes, false))
				using (BinaryReader directoryReader = new BinaryReader(directoryStream))
				{
					_manifest = ArchiveDirectorySerializer.ReadDirectory(directoryReader);
				}

				_info = new ArchiveInfo(
					header.Name,
					header.Version,
					header.DefaultCodec,
					header.BlockSize,
					header.CreatedUtcTicks,
					header.RecipeContentHash,
					_manifest.Entries.Count);
			}
		}

		/// <inheritdoc/>
		public ArchiveInfo Info
		{
			get { return _info; }
		}

		/// <inheritdoc/>
		public IReadOnlyArchiveManifest Manifest
		{
			get { return _manifest; }
		}

		/// <inheritdoc/>
		public bool TryGetEntry(string path, out ArchiveEntry entry)
		{
			return _manifest.TryGetEntry(path, out entry);
		}

		/// <inheritdoc/>
		public bool TryGetEntry(Guid guid, out ArchiveEntry entry)
		{
			return _manifest.TryGetEntry(guid, out entry);
		}

		/// <inheritdoc/>
		public bool TryOpenRead(string path, out Stream stream)
		{
			AssertNotDisposed();

			ArchiveEntry entry;

			if (!_manifest.TryGetEntry(path, out entry))
			{
				stream = null;
				return false;
			}

			return TryOpenPayload(entry, out stream);
		}

		/// <inheritdoc/>
		public bool TryOpenRead(Guid guid, out Stream stream)
		{
			AssertNotDisposed();

			ArchiveEntry entry;

			if (!_manifest.TryGetEntry(guid, out entry))
			{
				stream = null;
				return false;
			}

			return TryOpenPayload(entry, out stream);
		}

		/// <inheritdoc/>
		public bool TryReadAllBytes(string path, out byte[] bytes)
		{
			Stream stream;

			if (!TryOpenRead(path, out stream))
			{
				bytes = null;
				return false;
			}

			using (stream)
			{
				bytes = ReadAll(stream);
			}

			return true;
		}

		/// <inheritdoc/>
		public bool TryReadAllBytes(Guid guid, out byte[] bytes)
		{
			Stream stream;

			if (!TryOpenRead(guid, out stream))
			{
				bytes = null;
				return false;
			}

			using (stream)
			{
				bytes = ReadAll(stream);
			}

			return true;
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			_disposed = true;
		}

		private bool TryOpenPayload(ArchiveEntry entry, out Stream stream)
		{
			if (entry.StoredLength < 0 || entry.RawLength < 0)
				throw new ArchiveFormatException("Negative payload length in manifest entry '" + entry.Path + "'.");

			// Dedicated archive stream per payload stream; owned by the returned stream.
			Stream archiveStream = _openReadStream();

			try
			{
				if (archiveStream.Length < entry.DataOffset + entry.StoredLength)
					throw new ArchiveFormatException("Truncated archive: payload of '" + entry.Path + "' lies outside the file.");

				// Payloads are ALWAYS block-framed on disk ([Int32 stored length]
				// [stored bytes] per block, see ArchiveWriter.WritePayload), so
				// StoredLength includes the per-block 4-byte frame headers.
				// The raw region is de-framed (and decompressed when the codec
				// is not None) to RawLength bytes; the returned stream's
				// Length is RawLength.
				IArchiveCodec codec = _codecRegistry.Resolve(entry.Codec);

				Stream payload = new DecompressingReadStream(
					archiveStream,
					entry.DataOffset,
					entry.RawLength,
					_info.BlockSize,
					codec);

				stream = new HashVerifyingReadStream(payload, entry.ContentHash, "payload of '" + entry.Path + "'");

				return true;
			}
			catch
			{
				archiveStream.Dispose();
				throw;
			}
		}

		private static byte[] ReadAll(Stream stream)
		{
			long length = stream.Length;

			if (length > int.MaxValue)
				throw new ArchiveFormatException("Payload too large to materialize: " + length + " bytes.");

			byte[] result = new byte[(int)length];

			int read = 0;

			while (read < result.Length)
			{
				int chunk = stream.Read(result, read, result.Length - read);

				if (chunk <= 0)
					break;

				read += chunk;
			}

			if (read != result.Length)
				Array.Resize(ref result, read);

			return result;
		}

		private void AssertNotDisposed()
		{
			if (_disposed)
				throw new ObjectDisposedException(nameof(FileArchive));
		}
	}
}
