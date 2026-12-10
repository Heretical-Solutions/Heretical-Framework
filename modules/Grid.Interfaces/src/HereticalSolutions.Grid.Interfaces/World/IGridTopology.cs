using System.Collections.Generic;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Registry of grid instances + connections between them, homogeneous in cell type.
	/// Single-sourced cross-grid resolution and cross-grid
	/// cell reads.
	/// </summary>
	public interface IGridTopology<TCell> where TCell : struct
	{
		bool Register<TMap>(IGridInstance<TCell> instance) where TMap : struct;

		bool Unregister(int gridId);

		bool TryGetPlacement(int gridId, out GridPlacement placement);

		bool TryGetBounds(int gridId, out int width, out int height);

		bool IsInBounds(int gridId, GridCoordinates coords);

		IEnumerable<int> GridIds { get; }

		// --- Cell reads (address-carried) ---

		bool TryReadCell(GridAddress address, out TCell cell);

		bool TryWriteCell(GridAddress address, in TCell cell);

		// --- Connections ---

		void Connect(in GridConnection connection);

		bool Disconnect(GridAddress source, GridAddress target);

		bool TryGetConnections(GridAddress source, out List<GridConnection> connections);

		void RemoveAllConnectionsTo(int gridId);

		// --- Resolution ---

		/// <summary>
		/// Resolves an address — possibly out-of-bounds on its grid — through connections
		/// to a concrete in-bounds address, if the required permissions allow it.
		/// Handles diagonal corner crossings on both axes.
		/// </summary>
		bool TryResolve(
			GridAddress address,
			GridConnectionPermissions required,
			out GridAddress resolved);

		// --- Placement updates ---

		void SetPlacement(int gridId, in GridPlacement placement);

		/// <summary>Repairs auto-detected (Neighbor) edges of dirty grids. Explicit connections survive.</summary>
		void RebuildDirtyConnections();
	}
}
