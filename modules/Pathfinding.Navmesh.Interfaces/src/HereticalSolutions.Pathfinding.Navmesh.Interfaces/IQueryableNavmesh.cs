using HereticalSolutions.Navmesh;

using System.Numerics;

namespace HereticalSolutions.Pathfinding.Navmesh
{
	/// <summary>
	/// A navmesh ready for Detour queries: wraps the cached native navmesh built
	/// once from a bake result or deserialized from persisted tile data.
	/// </summary>
	/// <remarks>
	/// Disposing releases the native navmesh reference; queries after disposal
	/// return <see cref="PathStatus.NotReady"/>.
	/// </remarks>
	public interface IQueryableNavmesh : System.IDisposable
	{
		/// <summary>Whether the native navmesh is built and usable.</summary>
		bool IsValid { get; }

		/// <summary>The build-space bounds of the navmesh.</summary>
		NavmeshBounds Bounds { get; }

		/// <summary>
		/// Snaps a position to the closest point on the navmesh within
		/// <paramref name="searchExtents"/>.
		/// </summary>
		bool TrySnap(
			Vector3 position,
			Vector3 searchExtents,
			out Vector3 snapped);
	}
}