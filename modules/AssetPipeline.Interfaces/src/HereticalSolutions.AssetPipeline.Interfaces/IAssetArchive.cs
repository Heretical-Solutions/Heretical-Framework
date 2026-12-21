using System;
using System.IO;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// A mounted, runtime-immutable asset archive. The directory (manifest) is
	/// eager; payload bytes are lazy — <see cref="TryOpenRead(string, out Stream)"/>
	/// returns a ranged read window over the underlying storage.
	/// </summary>
	public interface IAssetArchive : IDisposable
	{
		/// <summary>Archive-level metadata (name, version, content hash).</summary>
		ArchiveInfo Info { get; }

		/// <summary>The archive manifest (entries, chainlinks, dependency edges).</summary>
		IReadOnlyArchiveManifest Manifest { get; }

		/// <summary>
		/// Tries to find an entry by its VFS path.
		/// </summary>
		bool TryGetEntry(string path, out ArchiveEntry entry);

		/// <summary>
		/// Tries to find an entry by its guid.
		/// </summary>
		bool TryGetEntry(Guid guid, out ArchiveEntry entry);

		/// <summary>
		/// Opens a ranged, lazy read stream over the payload of the entry at
		/// <paramref name="path"/>. Returns false when no such entry exists.
		/// Per-file content checksums are verified as the stream is consumed;
		/// corruption surfaces as a typed exception, never silent wrong-bytes.
		/// </summary>
		bool TryOpenRead(string path, out Stream stream);

		/// <summary>
		/// Opens a ranged, lazy read stream over the payload of the entry with
		/// <paramref name="guid"/>. Returns false when no such entry exists.
		/// </summary>
		bool TryOpenRead(Guid guid, out Stream stream);

		/// <summary>
		/// Convenience: reads the whole payload of the entry at <paramref name="path"/>
		/// into a byte array. Returns false when no such entry exists.
		/// </summary>
		bool TryReadAllBytes(string path, out byte[] bytes);

		/// <summary>
		/// Convenience: reads the whole payload of the entry with <paramref name="guid"/>
		/// into a byte array. Returns false when no such entry exists.
		/// </summary>
		bool TryReadAllBytes(Guid guid, out byte[] bytes);
	}
}
