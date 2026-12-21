using System;
using System.Collections.Generic;
using System.IO;

namespace HereticalSolutions.AssetPipeline.Runtime.Tests
{
	/// <summary>
	/// Test-local in-memory <see cref="IAssetArchive"/>: a payload-backed
	/// stand-in for the archive family's real archive implementations, which
	/// live in the not-yet-landed AssetPipeline.Archives candidate. The runtime
	/// under test only consumes the landed <see cref="IAssetArchive"/> /
	/// <see cref="IReadOnlyArchiveManifest"/> contracts, so the fixtures drive
	/// it through this carrier. Payload bytes are served as read streams over
	/// the supplied byte arrays; an entry without payload bytes in the map
	/// (or an unknown path/guid) fails the read, mirroring the contract's
	/// "no readable payload" behavior. Per-file checksum verification is the
	/// archive family's responsibility and is not re-implemented here — the
	/// runtime never consumes entry checksums.
	/// </summary>
	public sealed class TestArchive : IAssetArchive
	{
		private readonly ArchiveInfo _info;
		private readonly IReadOnlyArchiveManifest _manifest;
		private readonly Dictionary<Guid, byte[]> _payloads;

		public TestArchive(
			ArchiveInfo info,
			IReadOnlyArchiveManifest manifest,
			IDictionary<Guid, byte[]> payloads)
		{
			_info = info;
			_manifest = manifest;
			_payloads = new Dictionary<Guid, byte[]>(payloads);
		}

		public ArchiveInfo Info
		{
			get { return _info; }
		}

		public IReadOnlyArchiveManifest Manifest
		{
			get { return _manifest; }
		}

		public bool TryGetEntry(string path, out ArchiveEntry entry)
		{
			IReadOnlyList<ArchiveEntry> entries = _manifest.Entries;

			for (int i = 0; i < entries.Count; i++)
			{
				if (entries[i].Path == path)
				{
					entry = entries[i];
					return true;
				}
			}

			entry = default;
			return false;
		}

		public bool TryGetEntry(Guid guid, out ArchiveEntry entry)
		{
			IReadOnlyList<ArchiveEntry> entries = _manifest.Entries;

			for (int i = 0; i < entries.Count; i++)
			{
				if (entries[i].Guid == guid)
				{
					entry = entries[i];
					return true;
				}
			}

			entry = default;
			return false;
		}

		public bool TryOpenRead(string path, out Stream stream)
		{
			stream = null;

			ArchiveEntry entry;

			if (!TryGetEntry(path, out entry))
				return false;

			byte[] payload;

			if (!_payloads.TryGetValue(entry.Guid, out payload) || payload == null)
				return false;

			stream = new MemoryStream(payload, false);

			return true;
		}

		public bool TryOpenRead(Guid guid, out Stream stream)
		{
			stream = null;

			byte[] payload;

			if (!_payloads.TryGetValue(guid, out payload) || payload == null)
				return false;

			stream = new MemoryStream(payload, false);

			return true;
		}

		public bool TryReadAllBytes(string path, out byte[] bytes)
		{
			bytes = null;

			ArchiveEntry entry;

			if (!TryGetEntry(path, out entry))
				return false;

			if (!_payloads.TryGetValue(entry.Guid, out bytes) || bytes == null)
			{
				bytes = null;
				return false;
			}

			return true;
		}

		public bool TryReadAllBytes(Guid guid, out byte[] bytes)
		{
			if (!_payloads.TryGetValue(guid, out bytes) || bytes == null)
			{
				bytes = null;
				return false;
			}

			return true;
		}

		public void Dispose()
		{
			// The payload map is owned by the fixtures; nothing to release.
		}
	}

	/// <summary>
	/// Test-local manifest carrier implementing the landed
	/// <see cref="IReadOnlyArchiveManifest"/> contract: entries plus the
	/// chainlink and dependency-edge tables, exactly as the fixtures author
	/// them.
	/// </summary>
	public sealed class TestManifest : IReadOnlyArchiveManifest
	{
		private readonly ArchiveEntry[] _entries;
		private readonly ChainlinkRecord[] _chainlinks;
		private readonly DependencyEdge[] _dependencies;

		public TestManifest(
			ArchiveEntry[] entries,
			ChainlinkRecord[] chainlinks,
			DependencyEdge[] dependencies)
		{
			_entries = entries;
			_chainlinks = chainlinks;
			_dependencies = dependencies;
		}

		public IReadOnlyList<ArchiveEntry> Entries
		{
			get { return _entries; }
		}

		public IReadOnlyList<ChainlinkRecord> Chainlinks
		{
			get { return _chainlinks; }
		}

		public IReadOnlyList<DependencyEdge> Dependencies
		{
			get { return _dependencies; }
		}
	}
}