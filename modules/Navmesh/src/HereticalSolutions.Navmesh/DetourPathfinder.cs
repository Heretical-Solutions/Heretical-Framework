using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using DotRecast.Core.Collections;
using DotRecast.Core.Numerics;
using DotRecast.Detour;

using HereticalSolutions.Logging;
using HereticalSolutions.Navmesh;

using System.Numerics;

namespace HereticalSolutions.Pathfinding.Navmesh
{
	/// <summary>
	/// Stateless Detour pathfinder. All per-call state is local — concurrent
	/// <see cref="FindPathAsync"/> calls are race-free, and the outcome lives on
	/// the returned <see cref="IPathResult"/> rather than on the finder.
	/// </summary>
	/// <remarks>
	/// Never rebuilds native navmesh data; queries run against the cached
	/// <see cref="DetourNavmesh"/>. Applies the request's area mask and per-area
	/// costs through a configured filter (the filter is fully honored by every
	/// query).
	/// </remarks>
	public class DetourPathfinder : IPathfinder
	{
		// Positions closer than this are considered identical (no off-mesh leg
		// is emitted between the requested point and its snap).
		private const float SnapEpsilon = 1e-4f;

		private readonly ILogger _logger;

		public DetourPathfinder(ILogger logger)
		{
			_logger = logger;
		}

		/// <inheritdoc/>
		public IPathResult FindPath(PathRequest request, IQueryableNavmesh navmesh)
		{
			if (navmesh == null || !navmesh.IsValid)
				return PathResult.Empty(PathStatus.NotReady);

			var settings = request.Settings ?? new PathfindingQuerySettings();

			if (!IsFinite(request.Start) || !IsFinite(request.End))
			{
				_logger?.LogWarning("DetourPathfinder: request contains NaN or infinite positions.");
				return PathResult.Empty(PathStatus.InvalidInput);
			}

			var detourNavmesh = navmesh as DetourNavmesh;

			if (detourNavmesh == null)
			{
				_logger?.LogError("DetourPathfinder: IQueryableNavmesh is not a DetourNavmesh; only DotRecast-backed navmeshes are supported.");
				return PathResult.Empty(PathStatus.InvalidInput);
			}

			try
			{
				return FindPathInternal(request, settings, detourNavmesh);
			}
			catch (Exception exception)
			{
				_logger?.LogError($"DetourPathfinder: FindPath failed with exception: {exception}");
				return PathResult.Empty(PathStatus.InvalidInput);
			}
		}

		/// <inheritdoc/>
		public Task<IPathResult> FindPathAsync(
			PathRequest request,
			IQueryableNavmesh navmesh,
			CancellationToken cancellationToken = default)
		{
			// Self-contained task: no instance state is touched inside, so
			// concurrent async calls cannot race.
			return Task.Run(
				() =>
				{
					cancellationToken.ThrowIfCancellationRequested();
					return FindPath(request, navmesh);
				},
				cancellationToken);
		}

		private IPathResult FindPathInternal(
			PathRequest request,
			PathfindingQuerySettings settings,
			DetourNavmesh navmesh)
		{
			var nativeNavmesh = navmesh.NativeNavMesh;
			var query = new DtNavMeshQuery(nativeNavmesh);
			var filter = CreateFilter(settings);

			var extents = ResolveSnapExtents(settings, navmesh.Bounds);

			// Snap endpoints.
			var startStatus = query.FindNearestPoly(
				ToRc(request.Start), extents, filter,
				out long startRef, out RcVec3f snappedStart, out _);

			if (startStatus.Failed() || startRef == 0)
				return PathResult.Empty(PathStatus.StartNotFound);

			var endStatus = query.FindNearestPoly(
				ToRc(request.End), extents, filter,
				out long endRef, out RcVec3f snappedEnd, out _);

			if (endStatus.Failed() || endRef == 0)
				return PathResult.Empty(PathStatus.EndNotFound);

			// Corridor search.
			int maxPath = Math.Max(1, settings.MaxPathPolygons);
			Span<long> corridor = stackalloc long[maxPath];

			var corridorStatus = query.FindPath(
				startRef, endRef, snappedStart, snappedEnd, filter,
				corridor, out int corridorCount, maxPath);

			if (corridorStatus.Failed() || corridorCount == 0)
				return PathResult.Empty(PathStatus.NoPath);

			bool truncated = corridorStatus.Has(DtStatus.DT_BUFFER_TOO_SMALL);

			// Straight path with corner flags.
			Span<DtStraightPath> straightPath = stackalloc DtStraightPath[maxPath];

			var straightStatus = query.FindStraightPath(
				snappedStart, snappedEnd,
				corridor.Slice(0, corridorCount), corridorCount,
				straightPath, out int cornerCount, maxPath,
				0);

			if (straightStatus.Failed() || cornerCount == 0)
				return PathResult.Empty(PathStatus.NoPath);

			bool straightTruncated = straightStatus.Has(DtStatus.DT_BUFFER_TOO_SMALL);

			if (truncated || straightTruncated)
			{
				_logger?.LogWarning($"DetourPathfinder: corridor exceeded MaxPathPolygons ({maxPath}); returning a partial path.");
			}

			var corners = BuildCorners(
				request, snappedStart, snappedEnd,
				straightPath, cornerCount,
				nativeNavmesh);

			var status = ResolveStatus(corridorStatus, straightStatus, truncated, straightTruncated, corridorCount, cornerCount);

			return new PathResult(status, corners, ComputeLength(corners), corridorCount);
		}

		private static PathStatus ResolveStatus(
			DtStatus corridorStatus,
			DtStatus straightStatus,
			bool truncated,
			bool straightTruncated,
			int corridorCount,
			int cornerCount)
		{
			if (truncated || straightTruncated)
				return PathStatus.Partial;

			if (corridorStatus.IsPartial() || straightStatus.IsPartial())
				return PathStatus.Partial;

			if (corridorCount == 0 || cornerCount == 0)
				return PathStatus.NoPath;

			return PathStatus.Success;
		}

		/// <summary>
		/// Builds the corner list: an optional off-mesh leg for the requested
		/// start, the straight-path corners with their polygon areas, and an
		/// optional off-mesh leg for the requested end.
		/// </summary>
		private PathCorner[] BuildCorners(
			PathRequest request,
			RcVec3f snappedStart,
			RcVec3f snappedEnd,
			Span<DtStraightPath> straightPath,
			int cornerCount,
			DtNavMesh nativeNavmesh)
		{
			bool prependStart = DistanceSquared(request.Start, ToVector3(snappedStart)) > SnapEpsilon * SnapEpsilon;
			bool appendEnd = DistanceSquared(request.End, ToVector3(snappedEnd)) > SnapEpsilon * SnapEpsilon;

			var corners = new List<PathCorner>(cornerCount + (prependStart ? 1 : 0) + (appendEnd ? 1 : 0));

			if (prependStart)
			{
				corners.Add(new PathCorner
				{
					Position = request.Start,
					OnNavmesh = false,
					Area = NavmeshAreas.NotWalkable,
				});
			}

			for (int i = 0; i < cornerCount; i++)
			{
				var corner = straightPath[i];

				// Note: Detour's straight-path refs are meaningful only for
				// start/end/off-mesh-connection corners; intermediate portal
				// corners carry 0 or a parent ref. Area is resolved only when a
				// real ref is present; otherwise NotWalkable(0) = "unknown".
				corners.Add(new PathCorner
				{
					Position = ToVector3(corner.pos),
					OnNavmesh = true,
					Area = LookupArea(nativeNavmesh, corner.refs),
				});
			}

			if (appendEnd)
			{
				corners.Add(new PathCorner
				{
					Position = request.End,
					OnNavmesh = false,
					Area = NavmeshAreas.NotWalkable,
				});
			}

			return corners.ToArray();
		}

		private static int LookupArea(DtNavMesh nativeNavmesh, long polyRef)
		{
			if (polyRef == 0)
				return NavmeshAreas.NotWalkable;

			var status = nativeNavmesh.GetPolyArea(polyRef, out int area);

			return status.Succeeded() ? area : NavmeshAreas.NotWalkable;
		}

		private static float ComputeLength(PathCorner[] corners)
		{
			float length = 0f;

			for (int i = 1; i < corners.Length; i++)
			{
				var delta = corners[i].Position - corners[i - 1].Position;
				length += delta.Length();
			}

			return length;
		}

		private static RcVec3f ResolveSnapExtents(PathfindingQuerySettings settings, NavmeshBounds bounds)
		{
			if (settings.SnapSearchExtents.HasValue)
			{
				var e = settings.SnapSearchExtents.Value;
				return new RcVec3f(
					Math.Max(0.01f, e.X),
					Math.Max(0.01f, e.Y),
					Math.Max(0.01f, e.Z));
			}

			// Derived from the navmesh bounds: generous but finite (an unbounded
			// extent poisons nearest-poly distance scoring).
			var size = bounds.Size;

			return new RcVec3f(
				Math.Max(1f, size.X * 0.5f),
				Math.Max(2f, size.Y * 0.5f),
				Math.Max(1f, size.Z * 0.5f));
		}

		private static IDtQueryFilter CreateFilter(PathfindingQuerySettings settings)
		{
			int includeFlags = settings.AreaMask & NavmeshAreaFlags.AllFlags;

			if (includeFlags == 0)
				includeFlags = NavmeshAreaFlags.AllFlags;

			var costs = settings.AreaCosts;
			if (costs == null || costs.Length < 17)
			{
				var defaults = new float[17];
				for (int i = 0; i < defaults.Length; i++)
					defaults[i] = 1f;
				costs = defaults;
			}

			// Detour's area cost array is indexed by polygon area id; a cost
			// <= 0 blocks the area.
			return new DtQueryDefaultFilter(includeFlags, 0, costs);
		}

		private static bool IsFinite(Vector3 value)
		{
			return !float.IsNaN(value.X) && !float.IsNaN(value.Y) && !float.IsNaN(value.Z)
				&& !float.IsInfinity(value.X) && !float.IsInfinity(value.Y) && !float.IsInfinity(value.Z);
		}

		private static RcVec3f ToRc(Vector3 value)
		{
			return new RcVec3f(value.X, value.Y, value.Z);
		}

		private static Vector3 ToVector3(RcVec3f value)
		{
			return new Vector3(value.X, value.Y, value.Z);
		}

		private static float DistanceSquared(Vector3 a, Vector3 b)
		{
			var d = a - b;
			return d.LengthSquared();
		}
	}
}