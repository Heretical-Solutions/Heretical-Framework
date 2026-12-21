using UnityEngine;

namespace HereticalSolutions.Grid.Unity
{
	/// <summary>
	/// Gizmo drawing for grid instances and connections (editor only).
	/// </summary>
	public static class GridDebugDraw
	{
		public static void DrawGrid(int width, int height, in GridPlacement placement, Color color)
		{
			Gizmos.color = color;

			UnityEngine.Vector3 origin = placement.Origin.ToUnity();
			UnityEngine.Quaternion rotation = placement.Rotation.ToUnity();

			float tileX = placement.TileSize.X;
			float tileY = placement.TileSize.Y;

			// Boundary.
			var bl = origin;
			var br = origin + rotation * new UnityEngine.Vector3(width * tileX, 0f, 0f);
			var tl = origin + rotation * new UnityEngine.Vector3(0f, 0f, height * tileY);
			var tr = origin + rotation * new UnityEngine.Vector3(width * tileX, 0f, height * tileY);

			Gizmos.DrawLine(bl, br);
			Gizmos.DrawLine(br, tr);
			Gizmos.DrawLine(tr, tl);
			Gizmos.DrawLine(tl, bl);

			Color inner = color * 0.5f;
			Gizmos.color = inner;

			for (int x = 1; x < width; x++)
			{
				var start = origin + rotation * new UnityEngine.Vector3(x * tileX, 0f, 0f);
				var end = start + rotation * new UnityEngine.Vector3(0f, 0f, height * tileY);
				Gizmos.DrawLine(start, end);
			}

			for (int y = 1; y < height; y++)
			{
				var start = origin + rotation * new UnityEngine.Vector3(0f, 0f, y * tileY);
				var end = start + rotation * new UnityEngine.Vector3(width * tileX, 0f, 0f);
				Gizmos.DrawLine(start, end);
			}
		}

		public static void DrawConnection<TCell>(
			IGridTopology<TCell> topology,
			in GridConnection connection)
			where TCell : struct
		{
			if (!topology.TryGetPlacement(connection.Source.GridId, out var sourcePlacement))
				return;

			if (!topology.TryGetPlacement(connection.Target.GridId, out var targetPlacement))
				return;

			UnityEngine.Vector3 from = sourcePlacement.GridToWorld(connection.Source.Coords).ToUnity()
				+ UnityEngine.Vector3.up * 0.5f;

			UnityEngine.Vector3 to = targetPlacement.GridToWorld(connection.Target.Coords).ToUnity()
				+ UnityEngine.Vector3.up * 0.5f;

			Gizmos.color = ColorForKind(connection.Kind);
			Gizmos.DrawLine(from, to);
			Gizmos.DrawSphere(to, 0.1f);
		}

		private static Color ColorForKind(GridConnectionKind kind)
		{
			switch (kind)
			{
				case GridConnectionKind.Neighbor: return Color.green;
				case GridConnectionKind.Portal: return Color.blue;
				case GridConnectionKind.Elevation: return Color.yellow;
				case GridConnectionKind.Interaction: return Color.magenta;
				case GridConnectionKind.Vertical: return Color.cyan;
				default: return Color.white;
			}
		}
	}
}
