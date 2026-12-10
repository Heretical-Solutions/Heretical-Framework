using System.Collections.Generic;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Sparse cell storage: infinite logical extent, cells exist only where written.
	/// The overlay for non-cell games (pathfinding influence, occupancy, heatmaps).
	/// </summary>
	public interface ISparseGridMap<TCell> : IGridMap<TCell> where TCell : struct
	{
		int OccupiedCellCount { get; }

		IEnumerable<KeyValuePair<GridCoordinates, TCell>> OccupiedCells { get; }

		bool Remove(GridCoordinates coords);

		void Clear();
	}
}
