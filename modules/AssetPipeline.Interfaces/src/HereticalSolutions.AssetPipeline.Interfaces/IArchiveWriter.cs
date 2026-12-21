using System;
using System.IO;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Bake-time archive writer: add entries, chainlinks, dependency edges, then
	/// finalize to a destination stream. Implementations are deterministic: the
	/// same inputs (including an explicit creation timestamp) produce a
	/// byte-identical archive.
	/// </summary>
	public interface IArchiveWriter
	{
		/// <summary>Archive-wide default codec for entries added without an override.</summary>
		ArchiveCodecId DefaultCodec { get; set; }

		/// <summary>Fixed block size used for chunked compression.</summary>
		int BlockSize { get; set; }

		/// <summary>xxHash64 content hash of the recipe set used to bake, recorded in the header.</summary>
		ulong RecipeContentHash { get; set; }

		/// <summary>
		/// Adds a payload to the archive.
		/// </summary>
		/// <param name="guid">Stable asset guid (assigned by tracking, not minted here).</param>
		/// <param name="name">Asset name.</param>
		/// <param name="typeTag">Type tag string (format tag chosen by the baker).</param>
		/// <param name="linkKind">Link-kind tag.</param>
		/// <param name="path">VFS path inside the archive (must be unique).</param>
		/// <param name="rawData">The raw (uncompressed) payload.</param>
		/// <param name="codec">Codec override, or null to use <see cref="DefaultCodec"/>.</param>
		void AddEntry(
			Guid guid,
			string name,
			string typeTag,
			string linkKind,
			string path,
			byte[] rawData,
			ArchiveCodecId? codec = null);

		/// <summary>
		/// Adds an authored chainlink (name → priority-ordered variants) to the manifest.
		/// </summary>
		void AddChainlink(string name, ChainlinkVariant[] variants);

		/// <summary>
		/// Declares that the asset <paramref name="from"/> depends on every guid in
		/// <paramref name="dependencies"/>.
		/// </summary>
		void AddDependencyEdge(Guid from, Guid[] dependencies);

		/// <summary>
		/// Validates, compresses and writes the archive to <paramref name="destination"/>.
		/// Deterministic: stable entry ordering (sorted by path, ordinal), fixed
		/// field order — same inputs produce byte-identical output.
		/// </summary>
		/// <param name="destination">Destination stream (must be seekable).</param>
		/// <param name="name">Human-readable archive name recorded in the header.</param>
		/// <param name="createdUtcTicks">
		/// Explicit creation timestamp (UTC ticks). Pass a fixed value in tests and
		/// CI bakes that must be byte-reproducible; pass DateTime.UtcNow.Ticks in
		/// production bakes.
		/// </param>
		void Finalize(Stream destination, string name, long createdUtcTicks);
	}
}
