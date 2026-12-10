namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Non-generic base for grid instances so the topology can hold heterogeneous maps.
	/// Placement is settable only within the Grid assembly (via GridTopology).
	/// </summary>
	public abstract class GridInstanceBase
	{
		public int GridId { get; }

		public abstract int Width { get; }

		public abstract int Height { get; }

		public GridPlacement Placement { get; internal set; }

		protected GridInstanceBase(int gridId, GridPlacement placement)
		{
			GridId = gridId;
			Placement = placement;
		}

		public bool IsInBounds(GridCoordinates coords)
			=> coords.X >= 0 && coords.X < Width && coords.Y >= 0 && coords.Y < Height;
	}
}
