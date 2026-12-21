using System.Numerics;

namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// One mesh worth of input geometry for navmesh generation: vertex positions,
	/// triangle indices (3 per triangle, into <see cref="Vertices"/>), and the
	/// area id to stamp on every polygon produced from this mesh.
	/// </summary>
	/// <remarks>
	/// Colliders, primitives and render meshes are all converted to this shape by
	/// the engine-specific layer; the core consumes triangles only. Vertices are
	/// expected in the same coordinate space as the build bounds.
	/// </remarks>
	public struct NavmeshVertexSource
	{
		/// <summary>Vertex positions in build space.</summary>
		public Vector3[] Vertices;

		/// <summary>Triangle indices, 3 per triangle, indexing <see cref="Vertices"/>.</summary>
		public int[] Triangles;

		/// <summary>
		/// Area id (see <see cref="NavmeshAreas"/>) assigned to all polygons
		/// produced from this mesh. Use <see cref="NavmeshAreas.Walkable"/> for
		/// regular ground; <see cref="NavmeshAreas.NotWalkable"/> excludes the
		/// geometry from queries entirely.
		/// </summary>
		public int Area;
	}
}