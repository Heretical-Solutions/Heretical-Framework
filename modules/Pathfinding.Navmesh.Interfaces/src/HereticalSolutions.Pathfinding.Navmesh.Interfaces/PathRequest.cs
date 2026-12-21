using System.Numerics;

namespace HereticalSolutions.Pathfinding.Navmesh
{
	/// <summary>
	/// Immutable pathfinding request: start/end positions in the navmesh's
	/// coordinate space plus the query configuration.
	/// </summary>
	public readonly struct PathRequest
	{
		public Vector3 Start { get; }

		public Vector3 End { get; }

		public PathfindingQuerySettings Settings { get; }

		public PathRequest(
			Vector3 start,
			Vector3 end,
			PathfindingQuerySettings settings)
		{
			Start = start;
			End = end;
			Settings = settings;
		}
	}
}