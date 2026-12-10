using System.Collections.Generic;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Sparse cell storage over a sign-safe packed coordinate key. Infinite logical
	/// extent; only written cells exist. The grid overlay for non-cell games.
	/// </summary>
	public class SparseGridMap<TCell> : ISparseGridMap<TCell> where TCell : struct
	{
		private readonly Dictionary<long, TCell> cells = new Dictionary<long, TCell>();

		public int OccupiedCellCount => cells.Count;

		public IEnumerable<KeyValuePair<GridCoordinates, TCell>> OccupiedCells
		{
			get
			{
				foreach (var pair in cells)
					yield return new KeyValuePair<GridCoordinates, TCell>(
						GridCoordinates.Unpack(pair.Key), pair.Value);
			}
		}

		public bool TryGet(GridCoordinates coords, out TCell cell)
			=> cells.TryGetValue(coords.Pack(), out cell);

		public bool TrySet(GridCoordinates coords, in TCell cell)
		{
			cells[coords.Pack()] = cell;
			return true;
		}

		public bool IsAvailable(GridCoordinates coords) => true;

		public bool Remove(GridCoordinates coords) => cells.Remove(coords.Pack());

		public void Clear() => cells.Clear();
	}
}
