using System;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Immutable archive-level metadata read from the archive header.
	/// </summary>
	public readonly struct ArchiveInfo
	{
		/// <summary>Human-readable archive name (bake-time label).</summary>
		public readonly string Name;

		/// <summary>Archive format version (rejects newer readers, migrates older).</summary>
		public readonly ushort FormatVersion;

		/// <summary>Archive-wide default codec id (used by entries without an explicit override).</summary>
		public readonly ArchiveCodecId DefaultCodecId;

		/// <summary>Fixed block size for chunked compression of stored payloads.</summary>
		public readonly int BlockSize;

		/// <summary>UTC creation timestamp of the bake, as <see cref="DateTime"/> ticks.</summary>
		public readonly long CreatedUtcTicks;

		/// <summary>xxHash64 content hash of the recipe set used to bake the archive.</summary>
		public readonly ulong RecipeContentHash;

		/// <summary>Number of entries in the archive manifest.</summary>
		public readonly int EntryCount;

		/// <summary>
		/// Creates the info record.
		/// </summary>
		public ArchiveInfo(
			string name,
			ushort formatVersion,
			ArchiveCodecId defaultCodecId,
			int blockSize,
			long createdUtcTicks,
			ulong recipeContentHash,
			int entryCount)
		{
			Name = name;
			FormatVersion = formatVersion;
			DefaultCodecId = defaultCodecId;
			BlockSize = blockSize;
			CreatedUtcTicks = createdUtcTicks;
			RecipeContentHash = recipeContentHash;
			EntryCount = entryCount;
		}

		/// <summary>
		/// Creation timestamp as a UTC <see cref="DateTime"/>.
		/// </summary>
		public DateTime CreatedUtc
		{
			get { return new DateTime(CreatedUtcTicks, DateTimeKind.Utc); }
		}
	}
}
