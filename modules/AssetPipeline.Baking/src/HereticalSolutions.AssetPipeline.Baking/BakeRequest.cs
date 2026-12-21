using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Baking
{
	/// <summary>
	/// Input to a headless bake (a `dotnet`/CI batch entry point; no editor
	/// UI). Source bytes are read through <see cref="ReadSourceBytes"/> — the
	/// byte-oriented contract: the bake reads each source ONCE into memory and
	/// hands importers an in-memory stream; sources can later come from an
	/// archive or a network fetch by swapping the delegate.
	/// </summary>
	public sealed class BakeRequest
	{
		/// <summary>
		/// One tracked source participating in the bake (tracking metadata —
		/// guid, VFS coordinates — supplied by the caller, typically from an
		/// asset-tracker scan).
		/// </summary>
		public sealed class Source
		{
			/// <summary>Absolute or host-relative path of the source file.</summary>
			public string FilePath;

			/// <summary>Virtual path used for importer dispatch and logging.</summary>
			public string VirtualPath;

			/// <summary>Tracker-assigned source guid.</summary>
			public Guid Guid;

			/// <summary>VFS archive identifier this source bakes into.</summary>
			public string VfsPath;

			/// <summary>Per-source processing hints (e.g. <c>texture.compress</c> = "true").</summary>
			public IReadOnlyDictionary<string, string> Hints;
		}

		/// <summary>Tracked sources, in any order (the bake sorts them deterministically).</summary>
		public List<Source> Sources = new List<Source>();

		/// <summary>
		/// Source byte reader (path → bytes). Required; the pipeline itself never
		/// opens files — this delegate is the OS-link seam.
		/// </summary>
		public Func<string, byte[]> ReadSourceBytes;

		/// <summary>Recipe-set content hash recorded in the archive header.</summary>
		public ulong RecipeContentHash;

		/// <summary>
		/// Explicit creation timestamp (UTC ticks). Fixed values produce
		/// byte-identical archives for identical inputs (CI bakes); pass
		/// DateTime.UtcNow.Ticks in production bakes.
		/// </summary>
		public long CreatedUtcTicks;

		/// <summary>Human-readable archive name recorded in the header.</summary>
		public string ArchiveName = "bake";
	}
}
