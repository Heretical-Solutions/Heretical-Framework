namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Dense flat row-major cell map. The DOD workhorse.
	/// </summary>
	public class GridMap<TCell> : IGridMap<TCell> where TCell : struct
	{
		private readonly int width;
		private readonly int height;
		private readonly TCell[] cells;

		public GridMap(int width, int height)
		{
			if (width < 1 || height < 1)
				throw new System.ArgumentOutOfRangeException("Grid dimensions must be >= 1");

			this.width = width;
			this.height = height;

			cells = new TCell[width * height];
		}

		public int Width => width;

		public int Height => height;

		public TCell[] Cells => cells;

		public bool TryGet(GridCoordinates coords, out TCell cell)
		{
			if (!IsAvailable(coords))
			{
				cell = default;
				return false;
			}

			cell = cells[coords.ToIndex(width)];
			return true;
		}

		public bool TrySet(GridCoordinates coords, in TCell cell)
		{
			if (!IsAvailable(coords))
				return false;

			cells[coords.ToIndex(width)] = cell;
			return true;
		}

		public bool IsAvailable(GridCoordinates coords)
			=> coords.X >= 0 && coords.X < width && coords.Y >= 0 && coords.Y < height;
	}
}
