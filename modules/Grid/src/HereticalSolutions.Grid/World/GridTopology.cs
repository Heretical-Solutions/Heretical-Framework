using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Grid registry + connections, homogeneous in cell type.
	///
	/// Explicit connections (Portal/Elevation/Vertical/Interaction) are declared address
	/// pairs and survive placement changes (a docked ship's door stays wired).
	/// Auto-detected Neighbor edges exist only between coplanar axis-aligned grids and
	/// are rebuilt for dirty grids via RebuildDirtyConnections.
	/// </summary>
	public class GridTopology<TCell> : IGridTopology<TCell> where TCell : struct
	{
		private sealed class GridEntry
		{
			public IGridInstance<TCell> Instance;
			public GridPlacement Placement;
		}

		private readonly Dictionary<int, GridEntry> grids = new Dictionary<int, GridEntry>();

		private readonly Dictionary<GridAddress, List<GridConnection>> connections
			= new Dictionary<GridAddress, List<GridConnection>>();

		private readonly HashSet<int> dirtyGrids = new HashSet<int>();

		/// <summary>Tolerance (fraction of tile size) for edge auto-detection snapping.</summary>
		public float EdgeDetectionTolerance { get; set; } = 0.5f;

		/// <summary>Raised when two grids are AABB-adjacent but no edges align.</summary>
		public event Action<int, int> OnMisalignedGrids;

		#region Registration

		public bool Register<TMap>(IGridInstance<TCell> instance) where TMap : struct
		{
			if (instance == null)
				throw new ArgumentNullException(nameof(instance));

			if (grids.ContainsKey(instance.GridId))
				return false;

			grids.Add(instance.GridId, new GridEntry
			{
				Instance = instance,
				Placement = instance.Placement,
			});

			// New grid: detect edges against everything already registered.
			foreach (var otherId in grids.Keys)
				if (otherId != instance.GridId)
					TryAutoConnect(instance.GridId, otherId);

			return true;
		}

		public bool Unregister(int gridId)
		{
			if (!grids.Remove(gridId))
				return false;

			RemoveAllConnectionsTo(gridId);
			dirtyGrids.Remove(gridId);

			return true;
		}

		public bool TryGetPlacement(int gridId, out GridPlacement placement)
		{
			if (grids.TryGetValue(gridId, out var entry))
			{
				placement = entry.Placement;
				return true;
			}

			placement = default;
			return false;
		}

		public bool TryGetBounds(int gridId, out int width, out int height)
		{
			if (grids.TryGetValue(gridId, out var entry))
			{
				width = entry.Instance.Width;
				height = entry.Instance.Height;
				return true;
			}

			width = 0;
			height = 0;
			return false;
		}

		public bool IsInBounds(int gridId, GridCoordinates coords)
		{
			return grids.TryGetValue(gridId, out var entry)
				&& entry.Instance.IsInBounds(coords);
		}

		public IEnumerable<int> GridIds => grids.Keys;

		#endregion

		#region Cell access

		public bool TryReadCell(GridAddress address, out TCell cell)
		{
			cell = default;

			if (!grids.TryGetValue(address.GridId, out var entry))
				return false;

			return entry.Instance.Map.TryGet(address.Coords, out cell);
		}

		public bool TryWriteCell(GridAddress address, in TCell cell)
		{
			if (!grids.TryGetValue(address.GridId, out var entry))
				return false;

			return entry.Instance.Map.TrySet(address.Coords, cell);
		}

		#endregion

		#region Connections

		public void Connect(in GridConnection connection)
		{
			if (!connection.IsValid)
				throw new ArgumentException("[GridTopology] Connection kind must not be None");

			AddOneWay(connection);

			if (connection.Bidirectional)
			{
				AddOneWay(new GridConnection(
					connection.Target,
					connection.Source,
					connection.Kind,
					connection.Permissions,
					bidirectional: true,
					customData: connection.CustomData));
			}
		}

		private void AddOneWay(in GridConnection connection)
		{
			if (!connections.TryGetValue(connection.Source, out var list))
			{
				list = new List<GridConnection>();
				connections.Add(connection.Source, list);
			}

			for (int i = 0; i < list.Count; i++)
			{
				if (!list[i].Target.Equals(connection.Target))
					continue;

				// Explicit (non-Neighbor) connections take precedence over auto-detected
				// Neighbor edges; an explicit declaration redefines the link.
				bool existingIsExplicit = list[i].Kind != GridConnectionKind.Neighbor;
				bool incomingIsAuto = connection.Kind == GridConnectionKind.Neighbor;

				if (existingIsExplicit && incomingIsAuto)
					return; // keep the explicit connection

				list[i] = connection; // replace (explicit overrides, or same-kind refresh)
				return;
			}

			list.Add(connection);
		}

		public bool Disconnect(GridAddress source, GridAddress target)
		{
			bool removed = false;

			if (connections.TryGetValue(source, out var list))
			{
				removed = list.RemoveAll(c => c.Target.Equals(target)) > 0;

				if (list.Count == 0)
					connections.Remove(source);
			}

			return removed;
		}

		public bool TryGetConnections(GridAddress source, out List<GridConnection> outConnections)
			=> connections.TryGetValue(source, out outConnections);

		public void RemoveAllConnectionsTo(int gridId)
		{
			var emptySources = new List<GridAddress>();

			foreach (var pair in connections)
			{
				pair.Value.RemoveAll(c =>
					c.Target.GridId == gridId || c.Source.GridId == gridId);

				if (pair.Key.GridId == gridId || pair.Value.Count == 0)
					emptySources.Add(pair.Key);
			}

			foreach (var key in emptySources)
				connections.Remove(key);
		}

		#endregion

		#region Resolution

		public bool TryResolve(
			GridAddress address,
			GridConnectionPermissions required,
			out GridAddress resolved)
		{
			resolved = address;

			for (int hops = 0; ; hops++)
			{
				if (IsInBounds(resolved.GridId, resolved.Coords))
					return true;

				// The address after eight transitions is valid; a ninth is not.
				if (hops >= 8)
					return false;

				if (!TryGetBounds(resolved.GridId, out int width, out int height))
					return false;

				// BOTH axes evaluated — no else-if (legacy G2: diagonal corners resolve).
				int dx = 0;
				int dy = 0;

				if (resolved.Coords.X < 0) dx = -1;
				else if (resolved.Coords.X >= width) dx = 1;

				if (resolved.Coords.Y < 0) dy = -1;
				else if (resolved.Coords.Y >= height) dy = 1;

				if (dx == 0 && dy == 0)
					return true;

				var current = resolved;
				var inside = new GridCoordinates(
					dx < 0 ? 0 : dx > 0 ? width - 1 : resolved.Coords.X,
					dy < 0 ? 0 : dy > 0 ? height - 1 : resolved.Coords.Y);

				if (!TryGetConnections(new GridAddress(resolved.GridId, inside), out var list))
					return false;

				bool advanced = false;

				for (int i = 0; i < list.Count; i++)
				{
					var connection = list[i];

					if (!connection.Permissions.Allows(required))
						continue;

					if (connection.Kind == GridConnectionKind.None
						|| connection.Kind == GridConnectionKind.Interaction)
						continue; // interaction markers are not traversable

					bool crossesX = false;
					bool crossesY = false;

					if (connection.Kind == GridConnectionKind.Neighbor)
					{
						GetNeighborCrossAxes(
							current.GridId, connection.Target.GridId,
							out crossesX, out crossesY);

						// At an edge/corner, follow the axis actually being crossed instead
						// of an arbitrary lateral edge attached to the same cell.
						if ((dx == 0 && !crossesY)
							|| (dy == 0 && !crossesX)
							|| (!crossesX && !crossesY))
							continue;
					}

					resolved = connection.Target;

					if (connection.Kind == GridConnectionKind.Neighbor)
					{
						// Preserve the other axis's residual for diagonal crossings. The
						// following Neighbor hop consumes it; explicit portals are unchanged.
						if (crossesX && dy != 0)
							resolved.Coords.Y += current.Coords.Y - inside.Y;
						if (crossesY && dx != 0)
							resolved.Coords.X += current.Coords.X - inside.X;
					}

					advanced = true;
					break;
				}

				if (!advanced)
					return false;
			}
		}

		private void GetNeighborCrossAxes(
			int sourceGrid,
			int targetGrid,
			out bool crossesX,
			out bool crossesY)
		{
			crossesX = false;
			crossesY = false;

			if (!grids.TryGetValue(sourceGrid, out var source)
				|| !grids.TryGetValue(targetGrid, out var target))
				return;

			float deltaX = Math.Abs(target.Placement.Origin.X - source.Placement.Origin.X);
			float deltaY = Math.Abs(target.Placement.Origin.Z - source.Placement.Origin.Z);

			if (deltaX < 1e-4f && deltaY < 1e-4f)
				return;

			// Auto-detection never connects diagonal origins. Choosing the dominant
			// axis also handles its documented small orthogonal snapping tolerance.
			if (deltaX >= deltaY)
				crossesX = true;
			else
				crossesY = true;
		}

		#endregion

		#region Placement updates

		public void SetPlacement(int gridId, in GridPlacement placement)
		{
			if (grids.TryGetValue(gridId, out var entry))
			{
				entry.Placement = placement;

				if (entry.Instance is GridInstanceBase instance)
					instance.Placement = placement;

				dirtyGrids.Add(gridId);
			}
		}

		public void RebuildDirtyConnections()
		{
			if (dirtyGrids.Count == 0)
				return;

			foreach (int gridId in dirtyGrids)
			{
				// Drop auto (Neighbor) edges touching this grid; explicit survive (legacy G6).
				var emptySources = new List<GridAddress>();

				foreach (var pair in connections)
				{
					pair.Value.RemoveAll(c =>
						c.Kind == GridConnectionKind.Neighbor
						&& (c.Source.GridId == gridId || c.Target.GridId == gridId));

					if (pair.Value.Count == 0)
						emptySources.Add(pair.Key);
				}

				foreach (var key in emptySources)
					connections.Remove(key);
			}

			// Re-detect among all pairs (terrain-scale grids are few; documented O(n²)).
			var ids = new List<int>(grids.Keys);

			for (int i = 0; i < ids.Count; i++)
			for (int j = i + 1; j < ids.Count; j++)
			{
				TryAutoConnect(ids[i], ids[j]);
			}

			dirtyGrids.Clear();
		}

		/// <summary>
		/// Auto-detects Neighbor edges between two coplanar axis-aligned grids.
		/// Arbitrary-angle adjacency is explicit-connection territory (docking is a
		/// design act, not a geometric accident).
		/// </summary>
		private void TryAutoConnect(int idA, int idB)
		{
			var a = grids[idA];
			var b = grids[idB];

			if (!IsIdentityRotation(a.Placement.Rotation)
				|| !IsIdentityRotation(b.Placement.Rotation))
				return;

			if (Math.Abs(a.Placement.Origin.Y - b.Placement.Origin.Y) > 1e-4f)
				return;

			if (a.Placement.TileSize != b.Placement.TileSize)
				return;

			float tileX = a.Placement.TileSize.X;
			float tileY = a.Placement.TileSize.Y;
			float toleranceX = tileX * EdgeDetectionTolerance;
			float toleranceY = tileY * EdgeDetectionTolerance;

			Vector2 aOrigin = new Vector2(a.Placement.Origin.X, a.Placement.Origin.Z);
			Vector2 bOrigin = new Vector2(b.Placement.Origin.X, b.Placement.Origin.Z);

			Vector2 delta = bOrigin - aOrigin;

			float right = a.Instance.Width * tileX;
			float left = -b.Instance.Width * tileX;
			float above = a.Instance.Height * tileY;
			float below = -b.Instance.Height * tileY;

			bool adjacentX = Math.Abs(delta.X - right) < toleranceX
				|| Math.Abs(delta.X - left) < toleranceX;

			bool adjacentY = Math.Abs(delta.Y - above) < toleranceY
				|| Math.Abs(delta.Y - below) < toleranceY;

			if (!adjacentX && !adjacentY)
				return;

			bool created = false;

			if (adjacentX && Math.Abs(delta.Y) < toleranceY)
			{
				bool bIsRight = delta.X > 0;

				int edgeA = bIsRight ? a.Instance.Width - 1 : 0;
				int edgeB = bIsRight ? 0 : b.Instance.Width - 1;

				int overlap = Math.Min(a.Instance.Height, b.Instance.Height);

				for (int y = 0; y < overlap; y++)
				{
					Connect(GridConnection.CreateDefault(
						new GridAddress(idA, new GridCoordinates(edgeA, y)),
						new GridAddress(idB, new GridCoordinates(edgeB, y)),
						GridConnectionKind.Neighbor));
				}

				created = overlap > 0;
			}

			if (adjacentY && Math.Abs(delta.X) < toleranceX)
			{
				bool bIsAbove = delta.Y > 0;

				int edgeA = bIsAbove ? a.Instance.Height - 1 : 0;
				int edgeB = bIsAbove ? 0 : b.Instance.Height - 1;

				int overlap = Math.Min(a.Instance.Width, b.Instance.Width);

				for (int x = 0; x < overlap; x++)
				{
					Connect(GridConnection.CreateDefault(
						new GridAddress(idA, new GridCoordinates(x, edgeA)),
						new GridAddress(idB, new GridCoordinates(x, edgeB)),
						GridConnectionKind.Neighbor));
				}

				created = created || overlap > 0;
			}

			if (!created)
				OnMisalignedGrids?.Invoke(idA, idB);
		}

		private static bool IsIdentityRotation(Quaternion rotation)
		{
			// Exact identity only for auto-detection. Yaw variants use explicit
			// connections.
			return Math.Abs(rotation.X) < 1e-6f
				&& Math.Abs(rotation.Y) < 1e-6f
				&& Math.Abs(rotation.Z) < 1e-6f
				&& Math.Abs(rotation.W - 1f) < 1e-6f;
		}

		#endregion
	}
}
