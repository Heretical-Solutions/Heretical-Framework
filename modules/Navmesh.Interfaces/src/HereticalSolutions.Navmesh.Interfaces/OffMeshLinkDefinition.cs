using System.Numerics;

namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// Definition of an off-mesh connection (jump, door, ladder, teleporter) to be
	/// incorporated into the generated navmesh.
	/// </summary>
	public struct OffMeshLinkDefinition
	{
		/// <summary>Link start position in build space.</summary>
		public Vector3 Start;

		/// <summary>Link end position in build space.</summary>
		public Vector3 End;

		/// <summary>
		/// Snap radius: both endpoints must land on a navmesh polygon within this
		/// distance to be connected. Links whose endpoints fail to snap are dropped
		/// at bake time with a warning.
		/// </summary>
		public float Radius;

		/// <summary>Area id (see <see cref="NavmeshAreas"/>) assigned to the link polygons.</summary>
		public int Area;

		/// <summary>Whether the link may be traversed in both directions.</summary>
		public bool Bidirectional;
	}
}