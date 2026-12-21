using System;

namespace HereticalSolutions.AssetPipeline.Processing.Cache
{
	/// <summary>
	/// Observable cache statistics (the bake report and the incremental-rebuild
	/// tests assert through these counters).
	/// </summary>
	public struct DerivedCacheStats
	{
		/// <summary>Successful lookups (products loaded from disk).</summary>
		public long Hits;

		/// <summary>Lookups that found no usable entry (absent or corrupt).</summary>
		public long Misses;

		/// <summary>Entries written.</summary>
		public long Stores;

		/// <summary>Entries evicted by the LRU cap.</summary>
		public long Evictions;

		/// <summary>
		/// Corrupt entries encountered (each is treated as a miss, never an
		/// error).
		/// </summary>
		public long Corruptions;

		/// <summary>Bytes currently stored (sum of entry sizes).</summary>
		public long BytesStored;
	}

	/// <summary>
	/// Settings for <see cref="DerivedCacheStore"/>.
	/// </summary>
	public sealed class DerivedCacheSettings
	{
		/// <summary>
		/// LRU size cap in bytes; entries are evicted least-recently-used first
		/// until the total size is back under the cap. Correctness never depends
		/// on cache presence. Default: 512 MB.
		/// </summary>
		public long MaxSizeBytes = 512L * 1024 * 1024;

		/// <summary>When true, the index file is rewritten after every mutation.</summary>
		public bool PersistIndexOnMutation = true;
	}
}
