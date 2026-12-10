using System.Collections.Generic;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// DDA raycast across the topology. Every step is a GridAddress; crossing a grid
	/// boundary re-bases coordinates via TryResolve.
	/// Blocking is a caller predicate, not a hardcoded flag.
	/// </summary>
	public static class GridRaycast
	{
			/// <summary>
		/// Cardinal-direction raycast. Returns visited addresses up to maxDistance cells,
		/// stopping after the first blocked cell (included). Empty list = ray left the
		/// topology immediately.
		/// </summary>
		public static List<GridAddress> Cast<TCell>(
			IGridTopology<TCell> topology,
			GridAddress start,
			GridCoordinates direction,
			int maxDistance,
			System.Func<TCell, bool> isBlocked,
			GridConnectionPermissions required = GridConnectionPermissions.Raycasting)
			where TCell : struct
		{
			var hits = new List<GridAddress>();

			var current = start;

			for (int step = 1; step <= maxDistance; step++)
			{
				var next = new GridAddress(current.GridId, current.Coords + direction);

				if (!topology.IsInBounds(next.GridId, next.Coords))
				{
					if (!topology.TryResolve(next, required, out next))
						break; // ray leaves the topology
				}

				hits.Add(next);

				if (topology.TryReadCell(next, out var cell) && isBlocked(cell))
					break;

				current = next;
			}

			return hits;
		}
	}
}
