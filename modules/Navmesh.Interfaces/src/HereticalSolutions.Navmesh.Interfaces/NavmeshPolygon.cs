namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// One polygon of a generated navmesh: a range of the triangle index buffer
	/// plus the area the polygon was stamped with at bake time.
	/// </summary>
	public struct NavmeshPolygon
	{
		/// <summary>
		/// Offset into the navmesh triangle index buffer where this polygon's
		/// triangles begin.
		/// </summary>
		public int TriangleOffset;

		/// <summary>Number of triangles (3 indices each) belonging to this polygon.</summary>
		public int TriangleCount;

		/// <summary>Area id (see <see cref="NavmeshAreas"/>) assigned at bake time.</summary>
		public int Area;
	}
}