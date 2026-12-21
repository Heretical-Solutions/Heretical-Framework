using System;
using System.Threading;
using System.Threading.Tasks;

using UnityEngine;

using HereticalSolutions.Navmesh.Unity;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Pathfinding.Navmesh.Unity
{
	/// <summary>
	/// Plain-C# path provider: owns the shared queryable navmesh for a surface
	/// plus a stateless <see cref="DetourPathfinder"/>. Constructed by agents (or
	/// a DI installer) — never a MonoBehaviour, so constructor injection works
	/// (the legacy MonoBehaviour pathfinder could not be injected here).
	/// </summary>
	public sealed class NavmeshPathProvider : IDisposable
	{
		private readonly NavmeshSurface _surface;

		private readonly DetourPathfinder _pathfinder;

		private readonly ILogger _logger;

		public NavmeshPathProvider(NavmeshSurface surface, ILogger logger = null)
		{
			_surface = surface ?? throw new ArgumentNullException(nameof(surface));
			_logger = logger;
			_pathfinder = new DetourPathfinder(logger);
		}

		/// <summary>The shared queryable navmesh of the bound surface.</summary>
		public IQueryableNavmesh Queryable => _surface.GetOrCreateQueryable();

		/// <summary>
		/// Finds a path between world-space positions on the bound surface.
		/// Handles the surface's bake-space transform.
		/// </summary>
		public IPathResult FindPath(Vector3 worldStart, Vector3 worldEnd, PathfindingQuerySettings settings = null)
		{
			var queryable = _surface.GetOrCreateQueryable();

			if (queryable == null || !queryable.IsValid)
				return PathResult.Empty(PathStatus.NotReady);

			var worldToBake = _surface.WorldToBake;

			var start = worldToBake.MultiplyPoint3x4(worldStart);
			var end = worldToBake.MultiplyPoint3x4(worldEnd);

			var request = new PathRequest(
				new System.Numerics.Vector3(start.x, start.y, start.z),
				new System.Numerics.Vector3(end.x, end.y, end.z),
				settings ?? new PathfindingQuerySettings());

			return _pathfinder.FindPath(request, queryable);
		}

		/// <summary>Async variant of <see cref="FindPath"/>.</summary>
		public Task<IPathResult> FindPathAsync(
			Vector3 worldStart,
			Vector3 worldEnd,
			PathfindingQuerySettings settings = null,
			CancellationToken cancellationToken = default)
		{
			var queryable = _surface.GetOrCreateQueryable();

			if (queryable == null || !queryable.IsValid)
				return Task.FromResult<IPathResult>(PathResult.Empty(PathStatus.NotReady));

			var worldToBake = _surface.WorldToBake;

			var start = worldToBake.MultiplyPoint3x4(worldStart);
			var end = worldToBake.MultiplyPoint3x4(worldEnd);

			var request = new PathRequest(
				new System.Numerics.Vector3(start.x, start.y, start.z),
				new System.Numerics.Vector3(end.x, end.y, end.z),
				settings ?? new PathfindingQuerySettings());

			return _pathfinder.FindPathAsync(request, queryable, cancellationToken);
		}

		/// <summary>
		/// Snaps a world-space position to the navmesh, handling the surface's
		/// bake-space transform. Returns false when nothing is within the extents.
		/// </summary>
		public bool TrySnap(Vector3 worldPosition, Vector3 searchExtents, out Vector3 worldSnapped)
		{
			worldSnapped = worldPosition;

			var queryable = _surface.GetOrCreateQueryable();
			if (queryable == null || !queryable.IsValid)
				return false;

			var bakePosition = _surface.WorldToBake.MultiplyPoint3x4(worldPosition);

			bool snapped = queryable.TrySnap(
				new System.Numerics.Vector3(bakePosition.x, bakePosition.y, bakePosition.z),
				new System.Numerics.Vector3(searchExtents.x, searchExtents.y, searchExtents.z),
				out var bakeSnapped);

			if (!snapped)
				return false;

			worldSnapped = _surface.BakeToWorld.MultiplyPoint3x4(
				new Vector3(bakeSnapped.X, bakeSnapped.Y, bakeSnapped.Z));

			return true;
		}

		public void Dispose()
		{
			// The queryable is owned by the surface (shared across providers);
			// nothing to release here.
		}
	}
}
