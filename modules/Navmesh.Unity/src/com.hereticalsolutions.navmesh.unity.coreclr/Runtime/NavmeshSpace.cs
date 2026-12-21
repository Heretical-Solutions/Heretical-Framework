namespace HereticalSolutions.Navmesh.Unity
{
	/// <summary>
	/// Coordinate space the navmesh is baked and stored in.
	/// </summary>
	public enum NavmeshSpace
	{
		/// <summary>Baked in world space; the navmesh does not move with the transform.</summary>
		World = 0,

		/// <summary>Baked in the surface's local space; world alignment follows the transform (moving platforms).</summary>
		Local = 1,
	}
}
