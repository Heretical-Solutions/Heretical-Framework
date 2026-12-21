using System.Collections.Generic;
using System.Reflection;

using DotRecast.Core.Numerics;
using DotRecast.Recast;

using HereticalSolutions.Logging;
using HereticalSolutions.Pathfinding.Navmesh;

using System.Numerics;

namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// The pure-data output of <see cref="RecastNavmeshBuilder"/>: vertices,
	/// triangles, polygons, links and bounds, plus the internal
	/// <see cref="RcBuilderResult"/> the Detour adapter consumes exactly once to
	/// build its queryable navmesh.
	/// </summary>
	/// <remarks>
	/// Implements the pathfinding layer's IDetourNavmeshSource via internal
	/// access, so no native handle ever crosses a public interface. Immutable
	/// after construction.
	/// </remarks>
	public class RecastNavmesh : INavmesh, IDetourNavmeshSource
	{
		private readonly Vector3[] _vertices;

		private readonly int[] _triangles;

		private readonly NavmeshPolygon[] _polygons;

		private readonly OffMeshLinkDefinition[] _offMeshLinks;

		private readonly NavmeshBounds _bounds;

		private readonly NavmeshBakeInfo _bakeInfo;

		private readonly bool _isValid;

		private readonly RcBuilderResult _builderResult;

		public RecastNavmesh(
			Vector3[] vertices,
			int[] triangles,
			NavmeshPolygon[] polygons,
			OffMeshLinkDefinition[] offMeshLinks,
			NavmeshBounds bounds,
			NavmeshBakeInfo bakeInfo,
			RcBuilderResult builderResult,
			ILogger logger)
		{
			_vertices = vertices;
			_triangles = triangles;
			_polygons = polygons;
			_offMeshLinks = offMeshLinks;
			_bounds = bounds;
			_bakeInfo = bakeInfo;
			_builderResult = builderResult;
			_logger = logger;

			_isValid = NavmeshValidation.Validate(_vertices, _triangles, null);

			if (!_isValid)
				logger?.LogWarning($"{nameof(RecastNavmesh)}: baked navmesh failed validation (empty or corrupt buffers).");
		}

		public IReadOnlyList<Vector3> Vertices => _vertices;

		public IReadOnlyList<int> Triangles => _triangles;

		public IReadOnlyList<NavmeshPolygon> Polygons => _polygons;

		public IReadOnlyList<OffMeshLinkDefinition> OffMeshLinks => _offMeshLinks;

		public NavmeshBounds Bounds => _bounds;

		public bool IsValid => _isValid;

		public NavmeshBakeInfo BakeInfo => _bakeInfo;

		/// <summary>
		/// The native Recast build result, for the Detour adapter only. Not part
		/// of any public interface.
		/// </summary>
		internal RcBuilderResult BuilderResult => _builderResult;

		/// <summary>
		/// The logger used when this navmesh produces its queryable. Kept from
		/// construction so the Detour adapter logs through the same channel.
		/// </summary>
		private readonly ILogger _logger;

		/// <summary>
		/// Builds the queryable Detour navmesh from this bake result. Intended to
		/// be called exactly once per bake; the caller caches the result.
		/// </summary>
		public IQueryableNavmesh CreateQueryable()
		{
			return DetourNavmesh.FromBakeResult(
				this,
				_bakeInfo.AgentHeight,
				_bakeInfo.AgentRadius,
				_bakeInfo.AgentMaxClimb,
				_logger);
		}

		/// <summary>
		/// The DotRecast assembly informational version, stamped into
		/// <see cref="NavmeshBakeInfo"/> so persisted navmeshes can detect format
		/// drift after a package upgrade.
		/// </summary>
		internal static string DetectDotRecastVersion()
		{
			var assembly = typeof(RcBuilder).Assembly;

			var attribute = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();

			return attribute?.InformationalVersion ?? assembly.GetName().Version?.ToString() ?? "unknown";
		}
	}
}