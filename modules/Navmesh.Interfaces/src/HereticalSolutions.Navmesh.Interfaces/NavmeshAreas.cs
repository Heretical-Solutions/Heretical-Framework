namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// Well-known area identifiers for navmesh polygons.
	/// </summary>
	/// <remarks>
	/// Area ids flow through the whole pipeline:
	/// scene source -> vertex source DTO -> Recast rasterization -> polygon flags
	/// -> query filter masks. Detour filter masks are 16-bit, so queryable area
	/// ids are capped at <see cref="MaxAreaId"/>.
	/// </remarks>
	public static class NavmeshAreas
	{
		/// <summary>
		/// Non-walkable area. Matches Recast's RC_NULL_AREA: polygons with this
		/// area get no walkable flags and are excluded from queries.
		/// </summary>
		public const int NotWalkable = 0;

		/// <summary>
		/// Default walkable ground area. Geometry sources should assign this
		/// explicitly; the builder does not silently remap <see cref="NotWalkable"/>.
		/// </summary>
		public const int Walkable = 1;

		/// <summary>
		/// Highest area id supported by the 16-bit query filter mask
		/// (area id n maps to flag bit 1 &lt;&lt; (n - 1)).
		/// </summary>
		public const int MaxAreaId = 16;
	}
}