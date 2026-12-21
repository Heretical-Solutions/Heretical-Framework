namespace HereticalSolutions.Navmesh.Unity
{
	/// <summary>
	/// Where <see cref="NavmeshSurface"/> collects its input geometry from.
	/// </summary>
	public enum NavmeshGeometrySourceMode
	{
		/// <summary>The surface's own MeshFilter mesh (moving-platform scenario).</summary>
		SelfMesh = 0,

		/// <summary>All meshes and colliders overlapping the bounds box.</summary>
		BoundsOverlap = 1,

		/// <summary>All meshes and colliders on the surface's child hierarchy.</summary>
		Children = 2,
	}
}
