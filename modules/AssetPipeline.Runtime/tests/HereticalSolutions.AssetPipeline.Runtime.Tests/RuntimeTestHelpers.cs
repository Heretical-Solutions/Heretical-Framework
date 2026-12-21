using System;
using System.Collections.Generic;
using System.IO;

namespace HereticalSolutions.AssetPipeline.Runtime.Tests
{
	/// <summary>
	/// Shared builders for the runtime manager test suite, re-hosted from the
	/// pinned family test helper: in-memory archives with manifest-consistent
	/// entries and temp content roots. Adapted to the landed contracts — the
	/// source helper built the archive family's InMemoryArchive/ArchiveManifest
	/// (not yet landed); the re-hosted builder assembles the test-local
	/// <see cref="TestArchive"/>/<see cref="TestManifest"/> carriers instead.
	/// </summary>
	public static class RuntimeTestHelpers
	{
		/// <summary>
		/// Test-local archive format version (the source helper read
		/// ArchiveFormat.CurrentVersion from the archive family). The runtime
		/// never consumes the format version; any positive value carries the
		/// fixture archives.
		/// </summary>
		private const ushort TestFormatVersion = 1;

		/// <summary>
		/// Test-local default block size (the source helper read
		/// ArchiveFormat.DefaultBlockSize from the archive family). The runtime
		/// never consumes the block size.
		/// </summary>
		private const int TestBlockSize = 65536;

		/// <summary>
		/// Computes a manifest-consistent <see cref="ArchiveEntry"/> for raw bytes.
		/// The content hash is a test-local FNV-1a 64 digest: the runtime never
		/// consumes entry checksums (per-file checksum verification is the
		/// archive family's responsibility), so the digest only keeps the
		/// fixture entries self-consistent.
		/// </summary>
		public static ArchiveEntry MakeEntry(
			Guid guid,
			string name,
			string typeTag,
			string linkKind,
			string path,
			byte[] payload)
		{
			return new ArchiveEntry(
				guid,
				name,
				typeTag,
				linkKind,
				path,
				0,
				payload != null ? payload.Length : 0,
				payload != null ? payload.Length : 0,
				ComputeContentHash(payload ?? new byte[0]),
				ArchiveCodecId.None);
		}

		/// <summary>
		/// Builds an in-memory archive from entries + payloads (+ optional
		/// chainlinks and dependency edges).
		/// </summary>
		public static TestArchive MemoryArchive(
			string archiveName,
			ArchiveEntry[] entries,
			IDictionary<Guid, byte[]> payloads,
			ChainlinkRecord[] chainlinks = null,
			DependencyEdge[] dependencies = null)
		{
			TestManifest manifest = new TestManifest(
				entries,
				chainlinks ?? new ChainlinkRecord[0],
				dependencies ?? new DependencyEdge[0]);

			ArchiveInfo info = new ArchiveInfo(
				archiveName,
				TestFormatVersion,
				ArchiveCodecId.None,
				TestBlockSize,
				ArchiveTestHelpers.FixedCreatedUtcTicks,
				0UL,
				entries.Length);

			return new TestArchive(info, manifest, payloads);
		}

		/// <summary>
		/// Creates an empty temp directory for OSLink content-root tests.
		/// </summary>
		public static string CreateContentRoot()
		{
			string path = Path.Combine(
				Path.GetTempPath(),
				"ap3-content-root-" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(path);

			return path;
		}

		/// <summary>
		/// Deletes a temp file or directory tree, ignoring absence.
		/// </summary>
		public static void CleanupPath(string path)
		{
			try
			{
				if (File.Exists(path))
					File.Delete(path);
				else if (Directory.Exists(path))
					Directory.Delete(path, true);
			}
			catch (IOException)
			{
				// Best effort cleanup of temp artifacts.
			}
			catch (UnauthorizedAccessException)
			{
			}
		}

		private static ulong ComputeContentHash(byte[] payload)
		{
			// FNV-1a 64-bit.
			ulong hash = 0xcbf29ce484222325UL;

			for (int i = 0; i < payload.Length; i++)
			{
				hash ^= payload[i];
				hash *= 0x100000001b3UL;
			}

			return hash;
		}
	}
}