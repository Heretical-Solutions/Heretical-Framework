using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// One asset in a cell's asset list. Assets whose world bounds span
	/// several cells (wide props, rotated placements) appear in EVERY
	/// overlapped cell's list — residency is refcounted per asset key, so
	/// such an asset loads once regardless of how many cells reference it
	/// (spec §2.1).
	/// </summary>
	public readonly struct StreamingAssetEntry
	{
		/// <summary>Loader-interpreted key (guid/address/path). Never parsed by the orchestrator.</summary>
		public readonly string Key;

		/// <summary>PersistenceV3 ITypeResolver alias.</summary>
		public readonly string TypeTag;

		/// <summary>Role of this asset in the cell.</summary>
		public readonly StreamingAssetRole Role;

		/// <summary>Baked size estimate in bytes; measured at runtime too.</summary>
		public readonly long EstimatedBytes;

		/// <summary>
		/// True world-space bounds of the asset (rotation included). May
		/// exceed the owning cell's bounds; the region index and HLOD proxy
		/// coverage are built over these.
		/// </summary>
		public readonly AABB3 WorldBounds;

		public StreamingAssetEntry(
			string key,
			string typeTag,
			StreamingAssetRole role,
			long estimatedBytes,
			in AABB3 worldBounds)
		{
			Key = key;
			TypeTag = typeTag;
			Role = role;
			EstimatedBytes = estimatedBytes;
			WorldBounds = worldBounds;
		}

		public override string ToString()
		{
			return $"Asset({Key}, {Role}, {EstimatedBytes}B)";
		}
	}
}
