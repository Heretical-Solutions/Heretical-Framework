using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Baked description of one streamable cell (editor-produced,
	/// runtime-read-only).
	/// </summary>
	public struct StreamingCellDescriptor
	{
		/// <summary>Cell identity.</summary>
		public StreamingCellId Id;

		/// <summary>HLOD parent; <see cref="StreamingCellId.Null"/> at pyramid roots.</summary>
		public StreamingCellId ParentId;

		/// <summary>LOD level in the HLOD pyramid. 0 = full detail.</summary>
		public int LodLevel;

		/// <summary>World-space bounds of the cell.</summary>
		public AABB3 Bounds;

		/// <summary>Baked screen-error metric; drives error-based LOD.</summary>
		public float ScreenErrorMetric;

		/// <summary>Baked memory estimate in bytes; measured at runtime too.</summary>
		public long EstimatedBytes;

		/// <summary>Assets of the cell (geometry, proxy, audio, scenes...).</summary>
		public StreamingAssetEntry[] Assets;

		/// <summary>Behavior flags (pinned, interior, no-evict, ...).</summary>
		public StreamingCellFlags Flags;

		public override string ToString()
		{
			return $"CellDescriptor({Id}, lod:{LodLevel}, {EstimatedBytes}B)";
		}
	}
}
