using System;
using System.Collections.Generic;

using DotRecast.Core;
using DotRecast.Core.Numerics;
using DotRecast.Recast;
using DotRecast.Recast.Geom;

using HereticalSolutions.Logging;

using System.Numerics;

namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// Recast-based <see cref="INavmeshBuilder"/>: voxelizes the source geometry,
	/// builds contours, polygon mesh and (optionally) detail mesh, and returns
	/// the result as pure engine-agnostic data (<see cref="RecastNavmesh"/>).
	/// </summary>
	/// <remarks>
	/// <para>This is the only class in the navmesh core that references DotRecast.
	/// Never returns null and never throws for degenerate input — failures yield
	/// an invalid navmesh and a log entry. Builds are deterministic for identical
	/// inputs and settings.</para>
	/// <para>Per-source area stamping replicates the Recast voxelization step
	/// with per-mesh area modifications (the stock rasterizer applies the build
	/// config's area modification to every triangle). The remainder of the
	/// pipeline — filtering, compact heightfield, partitioning, contours, poly
	/// mesh, detail mesh — is DotRecast's own, so off-mesh links, slope
	/// filtering and region handling behave exactly as stock Recast.</para>
	/// </remarks>
	public class RecastNavmeshBuilder : INavmeshBuilder
	{
		private const int MaxVertsPerPolygon = 6;

		// Recast's null-index marker inside polygon vertex loops.
		private const int RcMeshNullIndex = 0xFFFF;

		private readonly ILogger _logger;

		public RecastNavmeshBuilder(ILogger logger)
		{
			_logger = logger;
		}

		/// <inheritdoc/>
		public INavmesh Build(
			NavmeshBounds bounds,
			INavmeshSettings settings,
			INavmeshGeometrySource source)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));

			if (settings == null)
				throw new ArgumentNullException(nameof(settings));

			try
			{
				return BuildInternal(bounds, settings, source);
			}
			catch (Exception exception)
			{
				_logger?.LogError($"RecastNavmeshBuilder: build failed with exception: {exception}");

				return Empty(bounds, settings, null, null);
			}
		}

		private INavmesh BuildInternal(
			NavmeshBounds bounds,
			INavmeshSettings settings,
			INavmeshGeometrySource source)
		{
			if (settings is NavmeshSettings concrete)
			{
				var settingIssues = new List<string>();

				if (!concrete.Validate(settingIssues))
				{
					foreach (var issue in settingIssues)
						_logger?.LogWarning($"RecastNavmeshBuilder settings: {issue}");

					return Empty(bounds, settings, null, null);
				}
			}

			foreach (var mesh in source.Meshes)
			{
				if (mesh.Area < NavmeshAreas.NotWalkable || mesh.Area > NavmeshAreas.MaxAreaId)
					_logger?.LogWarning($"RecastNavmeshBuilder: source mesh has area id {mesh.Area} outside [0, {NavmeshAreas.MaxAreaId}]; clamping.");
			}

			foreach (var link in source.OffMeshLinks)
			{
				if (!bounds.Contains(link.Start) || !bounds.Contains(link.End))
					_logger?.LogWarning("RecastNavmeshBuilder: off-mesh link endpoint lies outside the build bounds; Detour will drop it if it fails to snap.");

				if (link.Radius < settings.CellSize * 2f)
					_logger?.LogWarning($"RecastNavmeshBuilder: off-mesh link radius {link.Radius} is below 2x cell size ({settings.CellSize * 2f}); endpoints may fail to snap.");
			}

			if (source.Meshes.Count == 0)
			{
				_logger?.LogWarning("RecastNavmeshBuilder: geometry source contains no meshes; producing an invalid (empty) navmesh.");

				return Empty(bounds, settings, source.OffMeshLinks, null);
			}

			var config = new RcConfig(
				RcPartition.WATERSHED,
				settings.CellSize,
				settings.CellHeight,
				settings.AgentMaxSlope,
				settings.AgentHeight,
				settings.AgentRadius,
				settings.AgentMaxClimb,
				settings.RegionMinSize,
				settings.RegionMergeSize,
				settings.EdgeMaxLen,
				settings.EdgeMaxError,
				MaxVertsPerPolygon,
				settings.DetailSampleDist,
				settings.DetailSampleMaxError,
				true,   // filter low-hanging obstacles
				true,   // filter ledge spans
				true,   // filter walkable low-height spans
				new RcAreaModification(NavmeshAreas.Walkable), // unused: per-mesh mods applied during voxelization
				settings.UseDetailMesh);

			var provider = new RecastGeometryProvider(source, bounds);

			var bmin = new RcVec3f(bounds.Min.X, bounds.Min.Y, bounds.Min.Z);
			var bmax = new RcVec3f(bounds.Max.X, bounds.Max.Y, bounds.Max.Z);

			var builderConfig = new RcBuilderConfig(config, bmin, bmax);

			// Voxelize with per-mesh area stamping, then hand the pipeline to
			// stock DotRecast (filter -> compact -> partition -> contours -> mesh).
			var context = new RcContext();
			var heightfield = Voxelize(context, provider, builderConfig);

			var result = new RcBuilder().Build(
				context,
				builderConfig.tileX,
				builderConfig.tileZ,
				provider,
				config,
				heightfield,
				true); // keep intermediate results for the Detour adapter

			if (result?.Mesh == null || result.Mesh.npolys == 0)
			{
				_logger?.LogWarning("RecastNavmeshBuilder: Recast produced no polygons (source geometry may be outside the bounds, too thin, or fully unwalkable).");

				return Empty(bounds, settings, source.OffMeshLinks, result);
			}

			var vertices = ExtractVertices(result, settings.UseDetailMesh);
			var triangles = ExtractTriangles(result, settings.UseDetailMesh, out var polygons);

			var navmesh = new RecastNavmesh(
				vertices,
				triangles,
				polygons,
				CopyLinks(source.OffMeshLinks),
				bounds,
				CreateBakeInfo(settings),
				result,
				_logger);

			_logger?.Log($"RecastNavmeshBuilder: built navmesh with {vertices.Length} vertices, {triangles.Length / 3} triangles, {polygons.Length} polygons, {source.OffMeshLinks.Count} off-mesh links.");

			return navmesh;
		}

		/// <summary>
		/// Replicates RcVoxelizations.BuildSolidHeightfield with a per-mesh
		/// <see cref="RcAreaModification"/> taken from
		/// <see cref="NavmeshVertexSource.Area"/>. Slope marking
		/// (MarkWalkableTriangles) still applies: faces steeper than
		/// AgentMaxSlope stay <see cref="NavmeshAreas.NotWalkable"/>.
		/// </summary>
		private static RcHeightfield Voxelize(
			RcContext context,
			RecastGeometryProvider provider,
			RcBuilderConfig builderConfig)
		{
			var config = builderConfig.cfg;

			var heightfield = new RcHeightfield(
				builderConfig.width,
				builderConfig.height,
				builderConfig.bmin,
				builderConfig.bmax,
				config.Cs,
				config.Ch,
				config.BorderSize);

			var meshes = provider.SourceMeshes;
			var meshAreas = provider.MeshAreas;

			for (int meshIndex = 0; meshIndex < meshes.Count; meshIndex++)
			{
				var mesh = meshes[meshIndex];
				float[] vertices = mesh.GetVerts();
				int[] triangles = mesh.GetTris();
				int triangleCount = triangles.Length / 3;

				int area = meshAreas[meshIndex];
				if (area < NavmeshAreas.NotWalkable)
					area = NavmeshAreas.NotWalkable;
				if (area > NavmeshAreas.MaxAreaId)
					area = NavmeshAreas.MaxAreaId;

				int[] triangleAreas = RcRecast.MarkWalkableTriangles(
					context,
					config.WalkableSlopeAngle,
					vertices,
					triangles,
					triangleCount,
					new RcAreaModification(area));

				RcRasterizations.RasterizeTriangles(
					context,
					vertices,
					triangles,
					triangleAreas,
					triangleCount,
					heightfield,
					config.WalkableClimb);
			}

			return heightfield;
		}

		private static RecastNavmesh Empty(
			NavmeshBounds bounds,
			INavmeshSettings settings,
			IReadOnlyList<OffMeshLinkDefinition> links,
			RcBuilderResult builderResult)
		{
			return new RecastNavmesh(
				Array.Empty<Vector3>(),
				Array.Empty<int>(),
				Array.Empty<NavmeshPolygon>(),
				links != null ? CopyLinks(links) : Array.Empty<OffMeshLinkDefinition>(),
				bounds,
				CreateBakeInfo(settings),
				builderResult,
				null);
		}

		private static NavmeshBakeInfo CreateBakeInfo(INavmeshSettings settings)
		{
			return new NavmeshBakeInfo(
				settings.CellSize,
				settings.CellHeight,
				settings.AgentHeight,
				settings.AgentRadius,
				settings.AgentMaxClimb,
				settings.AgentMaxSlope,
				RecastNavmesh.DetectDotRecastVersion());
		}

		private static OffMeshLinkDefinition[] CopyLinks(IReadOnlyList<OffMeshLinkDefinition> links)
		{
			var copy = new OffMeshLinkDefinition[links.Count];
			for (int i = 0; i < links.Count; i++)
				copy[i] = links[i];
			return copy;
		}

		/// <summary>
		/// Extracts display vertices. With a detail mesh the detail vertices are
		/// authoritative (they follow the heightfield); otherwise the coarse poly
		/// mesh vertices are de-quantized from voxel space to world units.
		/// </summary>
		private static Vector3[] ExtractVertices(RcBuilderResult result, bool useDetailMesh)
		{
			if (useDetailMesh && result.MeshDetail != null)
			{
				var detailVerts = result.MeshDetail.verts;
				var extracted = new Vector3[result.MeshDetail.nverts];

				for (int i = 0; i < extracted.Length; i++)
					extracted[i] = new Vector3(detailVerts[i * 3], detailVerts[i * 3 + 1], detailVerts[i * 3 + 2]);

				return extracted;
			}

			var mesh = result.Mesh;
			var coarse = new Vector3[mesh.nverts];

			for (int i = 0; i < mesh.nverts; i++)
			{
				coarse[i] = new Vector3(
					mesh.bmin.X + mesh.verts[i * 3] * mesh.cs,
					mesh.bmin.Y + mesh.verts[i * 3 + 1] * mesh.ch,
					mesh.bmin.Z + mesh.verts[i * 3 + 2] * mesh.cs);
			}

			return coarse;
		}

		/// <summary>
		/// Extracts triangles and per-polygon ranges/areas. Detail mesh: triangles
		/// are stored per polygon directly. Coarse mesh: each convex polygon is
		/// fan-triangulated from its vertex loop.
		/// </summary>
		private static int[] ExtractTriangles(
			RcBuilderResult result,
			bool useDetailMesh,
			out NavmeshPolygon[] polygons)
		{
			var mesh = result.Mesh;

			var triangleList = new List<int>();
			var polygonList = new List<NavmeshPolygon>();

			if (useDetailMesh && result.MeshDetail != null)
			{
				var detail = result.MeshDetail;

				for (int poly = 0; poly < mesh.npolys; poly++)
				{
					int vertexBase = detail.meshes[poly * 4];
					int triangleCount = detail.meshes[poly * 4 + 3];
					int triangleBase = detail.meshes[poly * 4 + 2] * 4;

					var polygon = new NavmeshPolygon
					{
						TriangleOffset = triangleList.Count,
						TriangleCount = triangleCount,
						Area = mesh.areas != null && poly < mesh.areas.Length ? mesh.areas[poly] : NavmeshAreas.NotWalkable,
					};

					for (int tri = 0; tri < triangleCount; tri++)
					{
						triangleList.Add(vertexBase + detail.tris[triangleBase + tri * 4]);
						triangleList.Add(vertexBase + detail.tris[triangleBase + tri * 4 + 1]);
						triangleList.Add(vertexBase + detail.tris[triangleBase + tri * 4 + 2]);
					}

					polygonList.Add(polygon);
				}
			}
			else
			{
				for (int poly = 0; poly < mesh.npolys; poly++)
				{
					int loopStart = poly * mesh.nvp * 2;

					var loop = new List<int>(mesh.nvp);
					for (int j = 0; j < mesh.nvp; j++)
					{
						int index = mesh.polys[loopStart + j];
						if (index == RcMeshNullIndex)
							break;
						loop.Add(index);
					}

					int trianglesInPolygon = Math.Max(0, loop.Count - 2);

					var polygon = new NavmeshPolygon
					{
						TriangleOffset = triangleList.Count,
						TriangleCount = trianglesInPolygon,
						Area = mesh.areas != null && poly < mesh.areas.Length ? mesh.areas[poly] : NavmeshAreas.NotWalkable,
					};

					for (int tri = 0; tri < trianglesInPolygon; tri++)
					{
						triangleList.Add(loop[0]);
						triangleList.Add(loop[tri + 1]);
						triangleList.Add(loop[tri + 2]);
					}

					polygonList.Add(polygon);
				}
			}

			polygons = polygonList.ToArray();
			return triangleList.ToArray();
		}
	}
}