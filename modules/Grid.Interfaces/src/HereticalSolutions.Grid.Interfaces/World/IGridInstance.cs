namespace HereticalSolutions.Grid
{
	/// <summary>
	/// A grid instance: a map of cells + placement in the world. Extends the non-generic
	/// base so the topology can hold heterogeneous maps.
	/// </summary>
	public interface IGridInstance<TCell> where TCell : struct
	{
		int GridId { get; }

		int Width { get; }

		int Height { get; }

		GridPlacement Placement { get; }

		IGridMap<TCell> Map { get; }

		bool IsInBounds(GridCoordinates coords);
	}
}
