using System;
using System.Collections.Generic;
using System.IO;

namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// In-memory archive: test double and POCO-host archive. Payloads are held in
	/// memory and verified against their manifest checksums exactly like file
	/// archives.
	/// </summary>
	public sealed class InMemoryArchive : IAssetArchive
	{
		private readonly ArchiveInfo _info;
		private readonly ArchiveManifest _manifest;
		private readonly Dictionary<Guid, byte[]> _payloads = new Dictionary<Guid, byte[]>();

		private bool _disposed;

		/// <summary>
		/// Creates an in-memory archive from explicit data.
		/// </summary>
		public InMemoryArchive(
			ArchiveInfo info,
			ArchiveManifest manifest,
			IDictionary<Guid, byte[]> payloads)
		{
			_info = info;
			_manifest = manifest;

			if (payloads != null)
			{
				foreach (KeyValuePair<Guid, byte[]> pair in payloads)
				{
					_payloads[pair.Key] = pair.Value;
				}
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
				bytes = ReadAll(stream, (int)stream.Length);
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
				bytes = ReadAll(stream, (int)stream.Length);
			}

			return true;
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			_disposed = true;
			_payloads.Clear();
		}

		private bool TryOpenPayload(ArchiveEntry entry, out Stream stream)
		{
			byte[] payload;

			if (!_payloads.TryGetValue(entry.Guid, out payload))
			{
				stream = null;
				return false;
			}

			stream = new HashVerifyingReadStream(
				new MemoryStream(payload, false),
				entry.ContentHash,
				entry.Path);

			return true;
		}

		private static byte[] ReadAll(Stream stream, int length)
		{
			byte[] result = new byte[length];

			int read = 0;

			while (read < length)
			{
				int chunk = stream.Read(result, read, length - read);

				if (chunk <= 0)
					break;

				read += chunk;
			}

			if (read != length)
				Array.Resize(ref result, read);

			return result;
		}

		private void AssertNotDisposed()
		{
			if (_disposed)
				throw new ObjectDisposedException(nameof(InMemoryArchive));
		}
	}
}
