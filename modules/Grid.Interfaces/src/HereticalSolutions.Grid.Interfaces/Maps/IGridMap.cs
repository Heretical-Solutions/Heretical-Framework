namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Pure cell storage — no world semantics. Get/Set return false (never throw) for
	/// out-of-bounds or unloaded coordinates.
	/// </summary>
	public interface IGridMap<TCell> where TCell : struct
	{
		bool TryGet(GridCoordinates coords, out TCell cell);

		bool TrySet(GridCoordinates coords, in TCell cell);

		bool IsAvailable(GridCoordinates coords);
	}
}
