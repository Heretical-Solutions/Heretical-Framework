using System.Collections.Generic;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Pathfinding helpers: neighborhoods, heuristics, movement-cost hooks.
	/// No A* here — this module provides primitives, not a pathfinder.
	/// </summary>
	public static class GridNeighbors
	{
		private static readonly GridCoordinates[] directions4 =
		{
			GridCoordinates.Up, GridCoordinates.Down,
			GridCoordinates.Left, GridCoordinates.Right,
		};

		private static readonly GridCoordinates[] directions8 =
		{
			GridCoordinates.Up, GridCoordinates.Down,
			GridCoordinates.Left, GridCoordinates.Right,
			new GridCoordinates(-1, -1), new GridCoordinates(1, -1),
			new GridCoordinates(-1, 1), new GridCoordinates(1, 1),
		};

		public static System.ReadOnlySpan<GridCoordinates> Directions4 => directions4;

		public static System.ReadOnlySpan<GridCoordinates> Directions8 => directions8;

		public static IEnumerable<GridCoordinates> Neighbors4(GridCoordinates coords)
		{
			for (int i = 0; i < directions4.Length; i++)
				yield return coords + directions4[i];
		}

		public static IEnumerable<GridCoordinates> Neighbors8(GridCoordinates coords)
		{
			for (int i = 0; i < directions8.Length; i++)
				yield return coords + directions8[i];
		}

		public static int Manhattan(GridCoordinates a, GridCoordinates b)
			=> System.Math.Abs(a.X - b.X) + System.Math.Abs(a.Y - b.Y);

		public static float Euclidean(GridCoordinates a, GridCoordinates b)
		{
			float dx = a.X - b.X;
			float dy = a.Y - b.Y;
			return System.MathF.Sqrt(dx * dx + dy * dy);
		}

		public static int Chebyshev(GridCoordinates a, GridCoordinates b)
			=> System.Math.Max(System.Math.Abs(a.X - b.X), System.Math.Abs(a.Y - b.Y));

		/// <summary>
		/// Movement cost hook: base cost (1, or sqrt(2) for diagonals) times the
		/// caller-provided per-cell multiplier.
		/// </summary>
		public static float MovementCost<TCell>(
			GridCoordinates from,
			GridCoordinates to,
			TCell toCell,
			System.Func<TCell, float> costMultiplier)
			where TCell : struct
		{
			bool diagonal = from.X != to.X && from.Y != to.Y;

			float cost = diagonal ? 1.41421356f : 1f;

			if (costMultiplier != null)
				cost *= costMultiplier(toCell);

			return cost;
		}
	}
}
