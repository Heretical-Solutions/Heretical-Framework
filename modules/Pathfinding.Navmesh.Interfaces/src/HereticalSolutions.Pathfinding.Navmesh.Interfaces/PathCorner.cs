using System.Numerics;

namespace HereticalSolutions.Pathfinding.Navmesh
{
	/// <summary>
	/// One corner of a found path. Corners marked <see cref="OnNavmesh"/> == false
	/// are off-mesh legs: the requested start/end when it lies off the navmesh
	/// surface, or an off-mesh link traversal endpoint.
	/// </summary>
	public struct PathCorner
	{
		/// <summary>Corner position in the navmesh's coordinate space.</summary>
		public Vector3 Position;

		/// <summary>False when the corner lies off the navmesh surface (off-mesh leg).</summary>
		public bool OnNavmesh;

		/// <summary>
		/// Area id (see NavmeshAreas) of the polygon under this corner;
		/// 0 (not walkable) for off-mesh corners.
		/// </summary>
		public int Area;
	}
}