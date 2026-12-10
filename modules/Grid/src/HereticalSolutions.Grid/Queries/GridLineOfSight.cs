namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Bresenham line-of-sight across the topology (Visibility permission aware).
	/// </summary>
	public static class GridLineOfSight
	{
		public static bool HasLineOfSight<TCell>(
			IGridTopology<TCell> topology,
			GridAddress from,
			GridAddress to,
			System.Func<TCell, bool> blocksVision)
			where TCell : struct
		{
			// LOS across grids walks the straight line in the source grid and resolves
			// out-of-bounds steps through Visibility-permitting connections.
			int x0 = from.Coords.X;
			int y0 = from.Coords.Y;
			int x1 = to.Coords.X;
			int y1 = to.Coords.Y;

			int dx = System.Math.Abs(x1 - x0);
			int dy = System.Math.Abs(y1 - y0);
			int sx = x0 < x1 ? 1 : -1;
			int sy = y0 < y1 ? 1 : -1;
			int err = dx - dy;

			var current = from;
			long steps = 0;
			long maxSteps = 1;

			// Endpoint coordinate deltas do not measure paths that cross grid boundaries.
			// Bound traversal by total registered cell capacity instead, retaining finite
			// cycle protection without rejecting shorter-coordinate cross-grid paths.
			foreach (int gridId in topology.GridIds)
			{
				if (!topology.TryGetBounds(gridId, out int width, out int height))
					continue;

				long cells = (long)width * height;
				if (cells <= 0)
					continue;

				maxSteps = cells >= int.MaxValue - maxSteps
					? int.MaxValue
					: maxSteps + cells;
			}

			while (steps++ < maxSteps)
			{
				if (current.Coords.X == to.Coords.X
					&& current.Coords.Y == to.Coords.Y
					&& current.GridId == to.GridId)
					return true;

				if (topology.TryReadCell(current, out var cell) && blocksVision(cell))
					return false;

				int e2 = 2 * err;

				if (e2 > -dy) { err -= dy; x0 += sx; }
				if (e2 < dx) { err += dx; y0 += sy; }

				var next = new GridAddress(current.GridId, new GridCoordinates(x0, y0));

				if (!topology.IsInBounds(next.GridId, next.Coords))
				{
					if (!topology.TryResolve(next, GridConnectionPermissions.Visibility, out next))
						return false;

					// After a grid transition, continue stepping in the new grid using the
					// same direction (rotation-aware LOS is the caller's concern — pass
					// rotated direction segments if needed).
				}

				current = next;
				x0 = current.Coords.X;
				y0 = current.Coords.Y;
			}

			return false;
		}
	}
}
