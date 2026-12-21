namespace HereticalSolutions.Pathfinding.Navmesh
{
	/// <summary>
	/// Outcome of a pathfinding request. <see cref="Partial"/> is a distinct,
	/// explicit state — a partial path is never silently reported as success.
	/// </summary>
	public enum PathStatus
	{
		/// <summary>Full path found from start to end.</summary>
		Success = 0,

		/// <summary>Only a partial path was found (end unreachable or corridor truncated).</summary>
		Partial = 1,

		/// <summary>No polygon found near the start position.</summary>
		StartNotFound = 2,

		/// <summary>No polygon found near the end position.</summary>
		EndNotFound = 3,

		/// <summary>Start and end polygons exist but no corridor connects them.</summary>
		NoPath = 4,

		/// <summary>The request itself is invalid (null data, NaN positions).</summary>
		InvalidInput = 5,

		/// <summary>The queryable navmesh is not built or not loaded.</summary>
		NotReady = 6,
	}
}