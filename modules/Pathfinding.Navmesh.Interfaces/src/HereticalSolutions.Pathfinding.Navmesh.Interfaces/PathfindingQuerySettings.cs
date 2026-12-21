using System.Numerics;

namespace HereticalSolutions.Pathfinding.Navmesh
{
	/// <summary>
	/// Query-time pathfinding configuration. Deliberately contains no agent
	/// locomotion fields (speed/acceleration live on the consumer) and no agent
	/// dimensions (those are bake-time parameters recorded in NavmeshBakeInfo).
	/// </summary>
	public class PathfindingQuerySettings
	{
		/// <summary>
		/// Bit mask of area flag bits the query may traverse. Area id n maps to
		/// bit 1 &lt;&lt; (n - 1). Defaults to every supported area except
		/// not-walkable.
		/// </summary>
		public int AreaMask { get; set; } = 0xFFFF;

		/// <summary>
		/// Traversal cost multiplier per area id (index 0 unused — not-walkable
		/// can never be traversed). A cost &lt;= 0 blocks the area entirely.
		/// </summary>
		public float[] AreaCosts { get; set; } = CreateDefaultAreaCosts();

		/// <summary>
		/// Half extents of the search box used to snap start/end positions to the
		/// navmesh. When null, extents are derived from the navmesh bounds.
		/// </summary>
		public Vector3? SnapSearchExtents { get; set; } = null;

		/// <summary>
		/// Maximum corridor size in polygons. Corridors exceeding the cap are
		/// reported as <see cref="PathStatus.Partial"/>, never silently truncated.
		/// </summary>
		public int MaxPathPolygons { get; set; } = 256;

		private static float[] CreateDefaultAreaCosts()
		{
			var costs = new float[17]; // 0 = not-walkable (unused), 1..16 = areas
			for (int i = 0; i < costs.Length; i++)
				costs[i] = 1f;
			return costs;
		}
	}
}