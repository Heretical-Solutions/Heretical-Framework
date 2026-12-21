namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// On-disk format constants for Heretical asset-pipeline archives.
	/// </summary>
	public static class ArchiveFormat
	{
		/// <summary>Magic bytes "AP3A" as a little-endian uint32 ('A','P','3','A').</summary>
		public const uint Magic = 0x41335041;

		/// <summary>Current archive format version. Readers reject anything newer.</summary>
		public const ushort CurrentVersion = 1;

		/// <summary>Current directory schema version (versioned-deserializer table key).</summary>
		public const ushort CurrentDirectoryVersion = 1;

		/// <summary>
		/// Serialized header size in bytes:
		/// magic (4) + version (2) + flags (2) + codec id (1) + reserved (1)
		/// + block size (4) + directory offset (8) + directory length (8)
		/// + directory checksum (8) + creation UTC ticks (8) + recipe content hash (8)
		/// + name (uint16 length-prefixed UTF-8, length field only) = 54 + name bytes.
		/// </summary>
		public const int FixedHeaderSize = 54;

		/// <summary>Default block size for chunked compression (64 KiB).</summary>
		public const int DefaultBlockSize = 65536;
	}
}
