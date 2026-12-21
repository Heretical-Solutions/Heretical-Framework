using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Read-only query facade over the baked world description. All spatial
	/// data (cell bounds, asset bounds) is expressed in GLOBAL authoring
	/// coordinates; consumers working in streaming space translate queries
	/// through <see cref="IWorldOffsetProvider"/> (spec §11).
	/// </summary>
	public interface IStreamingManifest
	{
		/// <summary>Number of cells in the manifest.</summary>
		int CellCount { get; }

		/// <summary>
		/// Looks up one cell descriptor by id.
		/// </summary>
		bool TryGet(StreamingCellId id, out StreamingCellDescriptor descriptor);

		/// <summary>
		/// Builds a spatial index over all cell bounds (loose octree
		/// default). Built fresh per call; the caller owns the result.
		/// </summary>
		ISpatialIndex<StreamingCellId, AABB3, Vector3> BuildRegionIndex();

		/// <summary>
		/// Enumerates the cells of one LOD level. Query facade — not a
		/// hot-path allocation-free iteration.
		/// </summary>
		IEnumerable<StreamingCellDescriptor> Level(int lodLevel);

		/// <summary>
		/// Enumerates every cell of the manifest.
		/// </summary>
		IEnumerable<StreamingCellDescriptor> All { get; }
	}
}
