using System;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Immutable manifest record for a single asset stored in the archive.
	/// </summary>
	public readonly struct ArchiveEntry
	{
		/// <summary>Stable asset guid (assigned by tracking at source time, never minted at mount).</summary>
		public readonly Guid Guid;

		/// <summary>Asset name (used by chainlink / name resolution).</summary>
		public readonly string Name;

		/// <summary>
		/// Type tag string (an ITypeResolver alias in the full pipeline; here an
		/// opaque format tag chosen by the baker, e.g. a Persistence format tag).
		/// </summary>
		public readonly string TypeTag;

		/// <summary>Link-kind tag (VFSLink/OSLink/RTLink/Symlink/Hardlink/Chainlink). Free-form string.</summary>
		public readonly string LinkKind;

		/// <summary>VFS path of the payload inside the archive (ordinal-unique).</summary>
		public readonly string Path;

		/// <summary>Absolute offset of the stored payload region inside the archive file.</summary>
		public readonly long DataOffset;

		/// <summary>Length of the raw (uncompressed) payload in bytes.</summary>
		public readonly long RawLength;

		/// <summary>Length of the stored payload region in bytes (≤ RawLength-ish for compressed data).</summary>
		public readonly long StoredLength;

		/// <summary>xxHash64 of the raw (uncompressed) content, verified on read.</summary>
		public readonly ulong ContentHash;

		/// <summary>Codec applied to this entry's stored payload.</summary>
		public readonly ArchiveCodecId Codec;

		/// <summary>
		/// Creates the entry record.
		/// </summary>
		public ArchiveEntry(
			Guid guid,
			string name,
			string typeTag,
			string linkKind,
			string path,
			long dataOffset,
			long rawLength,
			long storedLength,
			ulong contentHash,
			ArchiveCodecId codec)
		{
			Guid = guid;
			Name = name;
			TypeTag = typeTag;
			LinkKind = linkKind;
			Path = path;
			DataOffset = dataOffset;
			RawLength = rawLength;
			StoredLength = storedLength;
			ContentHash = contentHash;
			Codec = codec;
		}
	}
}
