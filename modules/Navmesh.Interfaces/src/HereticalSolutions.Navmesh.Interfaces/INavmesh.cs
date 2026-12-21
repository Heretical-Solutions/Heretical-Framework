using System.Collections.Generic;

using System.Numerics;

namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// A generated navmesh as pure, engine-agnostic data: vertices, triangles,
	/// polygons, off-mesh links and bounds.
	/// </summary>
	/// <remarks>
	/// Implementations are immutable after construction. Deliberately carries no
	/// native (Recast/Detour) handles — converting to a queryable navmesh is the
	/// responsibility of the pathfinding layer.
	/// </remarks>
	public interface INavmesh
	{
		/// <summary>Vertex positions in build space.</summary>
		IReadOnlyList<Vector3> Vertices { get; }

		/// <summary>Triangle indices, 3 per triangle, indexing <see cref="Vertices"/>.</summary>
		IReadOnlyList<int> Triangles { get; }

		/// <summary>Polygons with their triangle-buffer ranges and area ids.</summary>
		IReadOnlyList<NavmeshPolygon> Polygons { get; }

		/// <summary>Off-mesh links that were incorporated into the build.</summary>
		IReadOnlyList<OffMeshLinkDefinition> OffMeshLinks { get; }

		/// <summary>The volume the build covered.</summary>
		NavmeshBounds Bounds { get; }

		/// <summary>
		/// Whether the navmesh is usable: non-empty, valid indices, NaN-free.
		/// A build with no walkable output yields <c>false</c> rather than throwing.
		/// </summary>
		bool IsValid { get; }

		/// <summary>The settings and provenance this navmesh was baked with.</summary>
		NavmeshBakeInfo BakeInfo { get; }
	}
}