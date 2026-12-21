using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Baking
{
	/// <summary>
	/// The result of a bake: the full report plus the archive bytes (or the
	/// destination path when one was supplied). A FAILED bake carries the
	/// failures and wrote nothing (no partial archives).
	/// </summary>
	public sealed class BakeReport
	{
		/// <summary>One failing source's record.</summary>
		public sealed class SourceFailure
		{
			/// <summary>Virtual path of the failing source.</summary>
			public string SourceVirtualPath;

			/// <summary>The failure (typed recipe or importer exception).</summary>
			public System.Exception Exception;
		}

		/// <summary>Per-archive size accounting entry (measured, not guessed).</summary>
		public sealed class SizeEntry
		{
			/// <summary>Archive path.</summary>
			public string Path;

			/// <summary>Measured serialized payload size.</summary>
			public int Bytes;
		}

		/// <summary>True when every source baked and the archive was written.</summary>
		public bool Success;

		/// <summary>All source failures, in deterministic (source-path) order.</summary>
		public List<SourceFailure> Failures = new List<SourceFailure>();

		/// <summary>Informational warnings (orphan entries etc.), deterministic order.</summary>
		public List<string> Warnings = new List<string>();

		/// <summary>Measured per-entry sizes (the bake size report).</summary>
		public List<SizeEntry> Sizes = new List<SizeEntry>();

		/// <summary>Derived-cache hit/miss counters snapshot after the bake.</summary>
		public Processing.Cache.DerivedCacheStats CacheStats;

		/// <summary>The written archive's byte length (0 on failure).</summary>
		public long ArchiveBytes;
	}
}
