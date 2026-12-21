using System;
using System.Collections.Generic;

using DotRecast.Core.Numerics;
using DotRecast.Detour;
using DotRecast.Recast;

using HereticalSolutions.Logging;
using HereticalSolutions.Navmesh;

using System.Numerics;

namespace HereticalSolutions.Pathfinding.Navmesh
{
	/// <summary>
	/// Detour-backed <see cref="IQueryableNavmesh"/>: owns the single
	/// <see cref="DtNavMesh"/> built from a bake result (or deserialized tile
	/// data) and shares it across all queries. This is the only class besides
	/// <see cref="RecastNavmeshBuilder"/> that touches DotRecast.
	/// </summary>
	public sealed class DetourNavmesh : IQueryableNavmesh
	{
		// Regression-guard counter for tests: how many native DtNavMesh
		// constructions happened in this process. Queries must never increment it.
		internal static int _nativeBuildCount;

		private readonly ILogger _logger;

		private readonly NavmeshBounds _bounds;

		private DtNavMesh _navMesh;

		private bool _disposed;

		private DetourNavmesh(NavmeshBounds bounds, DtNavMesh navMesh, ILogger logger)
		{
			_bounds = bounds;
			_navMesh = navMesh;
			_logger = logger;
		}

		public bool IsValid => !_disposed && _navMesh != null;

		public NavmeshBounds Bounds => _bounds;

		/// <summary>
		/// The native navmesh, for the pathfinder only. Not exposed on the
		/// interface. Throws when disposed.
		/// </summary>
		internal DtNavMesh NativeNavMesh
		{
			get
			{
				if (_disposed || _navMesh == null)
					throw new InvalidOperationException($"{nameof(DetourNavmesh)}: navmesh is not built or has been disposed.");
				return _navMesh;
			}
		}

		/// <inheritdoc/>
		public bool TrySnap(
			Vector3 position,
			Vector3 searchExtents,
			out Vector3 snapped)
		{
			snapped = default;

			if (!IsValid)
				return false;

			var query = new DtNavMeshQuery(_navMesh);

			var status = query.FindNearestPoly(
				new RcVec3f(position.X, position.Y, position.Z),
				new RcVec3f(searchExtents.X, searchExtents.Y, searchExtents.Z),
				new DtQueryDefaultFilter(),
				out long nearestRef,
				out RcVec3f nearestPt,
				out bool isOverPoly);

			if (status.Failed() || nearestRef == 0)
				return false;

			snapped = new Vector3(nearestPt.X, nearestPt.Y, nearestPt.Z);
			return true;
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			_navMesh = null;
			_disposed = true;
		}

		/// <summary>
		/// Builds the queryable navmesh from a bake result. Called exactly once
		/// per bake; the result is cached by the caller. Never throws — returns
		/// an invalid instance on failure.
		/// </summary>
		public static DetourNavmesh FromBakeResult(
			RecastNavmesh bakeResult,
			float agentHeight,
			float agentRadius,
			float agentMaxClimb,
			ILogger logger)
		{
			if (bakeResult == null || !bakeResult.IsValid)
			{
				logger?.LogWarning("DetourNavmesh: bake result is null or invalid.");
				return new DetourNavmesh(default, null, logger);
			}

			try
			{
				var builderResult = bakeResult.BuilderResult;

				if (builderResult?.Mesh == null)
				{
					logger?.LogWarning("DetourNavmesh: bake result contains no polygon mesh.");
					return new DetourNavmesh(bakeResult.Bounds, null, logger);
				}

				var pmesh = builderResult.Mesh;
				var dmesh = builderResult.MeshDetail;

				var navParams = new DtNavMeshCreateParams
				{
					verts = pmesh.verts,
					vertCount = pmesh.nverts,
					polys = pmesh.polys,
					polyCount = pmesh.npolys,
					nvp = pmesh.nvp,
				};

				// Detail mesh (optional but improves snap accuracy).
				if (dmesh != null)
				{
					navParams.detailMeshes = dmesh.meshes;
					navParams.detailVerts = dmesh.verts;
					navParams.detailVertsCount = dmesh.nverts;
					navParams.detailTris = dmesh.tris;
					navParams.detailTriCount = dmesh.ntris;
				}

				// Area ids -> polygon flags (an explicit per-polygon flag
				// mapping; no magic-number area workaround).
				navParams.polyAreas = new int[pmesh.npolys];
				navParams.polyFlags = new int[pmesh.npolys];
				for (int i = 0; i < pmesh.npolys; i++)
				{
					int area = pmesh.areas != null && i < pmesh.areas.Length ? pmesh.areas[i] : NavmeshAreas.NotWalkable;
					navParams.polyAreas[i] = area;
					navParams.polyFlags[i] = NavmeshAreaFlags.ToFlag(area);
				}

				// Off-mesh connections recorded on the bake result (pure data).
				var links = bakeResult.OffMeshLinks;
				if (links != null && links.Count > 0)
				{
					navParams.offMeshConCount = links.Count;
					navParams.offMeshConVerts = new float[links.Count * 6];
					navParams.offMeshConRad = new float[links.Count];
					navParams.offMeshConDir = new int[links.Count];
					navParams.offMeshConAreas = new int[links.Count];
					navParams.offMeshConFlags = new int[links.Count];
					navParams.offMeshConUserID = new int[links.Count];

					for (int i = 0; i < links.Count; i++)
					{
						var link = links[i];
						navParams.offMeshConVerts[i * 6 + 0] = link.Start.X;
						navParams.offMeshConVerts[i * 6 + 1] = link.Start.Y;
						navParams.offMeshConVerts[i * 6 + 2] = link.Start.Z;
						navParams.offMeshConVerts[i * 6 + 3] = link.End.X;
						navParams.offMeshConVerts[i * 6 + 4] = link.End.Y;
						navParams.offMeshConVerts[i * 6 + 5] = link.End.Z;
						navParams.offMeshConRad[i] = link.Radius;
						navParams.offMeshConDir[i] = link.Bidirectional ? 1 : 0;
						navParams.offMeshConAreas[i] = link.Area;
						navParams.offMeshConFlags[i] = NavmeshAreaFlags.ToFlag(link.Area);
						navParams.offMeshConUserID[i] = 1000 + i;
					}
				}

				// Bounds and agent dimensions (required for correct snapping and
				// collision scoring on the native navmesh).
				navParams.bmin = pmesh.bmin;
				navParams.bmax = pmesh.bmax;
				navParams.walkableHeight = agentHeight;
				navParams.walkableRadius = agentRadius;
				navParams.walkableClimb = agentMaxClimb;
				navParams.cs = pmesh.cs;
				navParams.ch = pmesh.ch;
				navParams.buildBvTree = true;

				var tileData = DtNavMeshBuilder.CreateNavMeshData(navParams);

				if (tileData == null)
				{
					logger?.LogWarning("DetourNavmesh: CreateNavMeshData returned null.");
					return new DetourNavmesh(bakeResult.Bounds, null, logger);
				}

				var navMesh = new DtNavMesh();
				var status = navMesh.Init(tileData, MaxVertsPerPolygon(pmesh), 0);

				if (status.Failed())
				{
					logger?.LogWarning($"DetourNavmesh: DtNavMesh.Init failed with status {status}.");
					return new DetourNavmesh(bakeResult.Bounds, null, logger);
				}

				_nativeBuildCount++;

				logger?.Log($"DetourNavmesh: built queryable navmesh ({pmesh.npolys} polys, {navParams.offMeshConCount} off-mesh links).");

				return new DetourNavmesh(bakeResult.Bounds, navMesh, logger);
			}
			catch (Exception exception)
			{
				logger?.LogError($"DetourNavmesh: build failed with exception: {exception}");
				return new DetourNavmesh(bakeResult.Bounds, null, logger);
			}
		}

		/// <summary>
		/// Rebuilds the queryable navmesh from persisted Detour tile data (play
		/// mode / domain reload — no re-voxelization).
		/// </summary>
		public static DetourNavmesh FromTileData(
			byte[] tileData,
			NavmeshBounds bounds,
			int maxVertsPerPoly,
			ILogger logger)
		{
			if (tileData == null || tileData.Length == 0)
				return new DetourNavmesh(bounds, null, logger);

			try
			{
				using var stream = new System.IO.MemoryStream(tileData);
				using var reader = new System.IO.BinaryReader(stream);

				var navMesh = new DotRecast.Detour.Io.DtMeshSetReader().Read(reader, maxVertsPerPoly);

				if (navMesh == null)
				{
					logger?.LogWarning("DetourNavmesh: DtMeshSetReader returned null — tile data is corrupt or from an incompatible DotRecast version.");
					return new DetourNavmesh(bounds, null, logger);
				}

				_nativeBuildCount++;

				return new DetourNavmesh(bounds, navMesh, logger);
			}
			catch (Exception exception)
			{
				logger?.LogError($"DetourNavmesh: deserialize failed with exception: {exception}");
				return new DetourNavmesh(bounds, null, logger);
			}
		}

		/// <summary>
		/// Serializes the native navmesh to bytes for persistence. Returns null
		/// when the navmesh is not built.
		/// </summary>
		public byte[] EncodeTileData()
		{
			if (!IsValid)
				return null;

			try
			{
				using var stream = new System.IO.MemoryStream();
				using (var writer = new System.IO.BinaryWriter(stream))
				{
					new DotRecast.Detour.Io.DtMeshSetWriter().Write(
						writer,
						_navMesh,
						DotRecast.Core.RcByteOrder.LITTLE_ENDIAN,
						false);
				}
				return stream.ToArray();
			}
			catch (Exception exception)
			{
				_logger?.LogError($"DetourNavmesh: encode failed with exception: {exception}");
				return null;
			}
		}

		private static int MaxVertsPerPolygon(DotRecast.Recast.RcPolyMesh pmesh) => pmesh.nvp;
	}
}