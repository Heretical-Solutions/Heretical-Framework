using System.Collections.Generic;

namespace HereticalSolutions.Pathfinding.Navmesh
{
	/// <summary>
	/// Result of a pathfinding request. Immutable.
	/// </summary>
	public interface IPathResult
	{
		/// <summary>Detailed outcome; <see cref="PathStatus.Partial"/> is explicit.</summary>
		PathStatus Status { get; }

		/// <summary>True only for <see cref="PathStatus.Success"/>.</summary>
		bool IsSuccess { get; }

		/// <summary>Path corners in the navmesh's coordinate space, in traversal order.</summary>
		IReadOnlyList<PathCorner> Corners { get; }

		/// <summary>
		/// Sum of corner-to-corner Euclidean distances — the real path length,
		/// never an estimate.
		/// </summary>
		float Length { get; }

		/// <summary>Number of polygons the corridor traversed (diagnostics only).</summary>
		int PolygonsTraversed { get; }
	}
}