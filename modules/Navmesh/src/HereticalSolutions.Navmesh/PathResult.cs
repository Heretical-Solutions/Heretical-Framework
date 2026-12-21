using System.Collections.Generic;

namespace HereticalSolutions.Pathfinding.Navmesh
{
	/// <summary>
	/// Immutable <see cref="IPathResult"/> produced by <see cref="DetourPathfinder"/>.
	/// </summary>
	public sealed class PathResult : IPathResult
	{
		private static readonly PathCorner[] _noCorners = new PathCorner[0];

		private readonly PathCorner[] _corners;

		public PathResult(
			PathStatus status,
			PathCorner[] corners,
			float length,
			int polygonsTraversed)
		{
			Status = status;
			_corners = corners ?? _noCorners;
			Length = length;
			PolygonsTraversed = polygonsTraversed;
		}

		public PathStatus Status { get; }

		public bool IsSuccess => Status == PathStatus.Success;

		public IReadOnlyList<PathCorner> Corners => _corners;

		public float Length { get; }

		public int PolygonsTraversed { get; }

		/// <summary>Shared instance for a status that carries no corners.</summary>
		public static PathResult Empty(PathStatus status)
		{
			return new PathResult(status, _noCorners, 0f, 0);
		}
	}
}