namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Concrete grid instance. Dense map by default; a custom map (sparse, chunked) can
	/// be supplied. Placement updates go through GridTopology.SetPlacement so
	/// auto-detected edges can be repaired.
	/// </summary>
	public class GridInstance<TCell> : GridInstanceBase, IGridInstance<TCell>
		where TCell : struct
	{
		private readonly IGridMap<TCell> map;
		private readonly int width;
		private readonly int height;

		public GridInstance(int gridId, int width, int height, GridPlacement placement)
			: base(gridId, placement)
		{
			this.width = width;
			this.height = height;

			map = new GridMap<TCell>(width, height);
		}

		public GridInstance(
			int gridId,
			int width,
			int height,
			GridPlacement placement,
			IGridMap<TCell> map)
			: base(gridId, placement)
		{
			this.width = width;
			this.height = height;

			this.map = map ?? throw new System.ArgumentNullException(nameof(map));
		}

		public override int Width => width;

		public override int Height => height;

		public IGridMap<TCell> Map => map;
	}
}
