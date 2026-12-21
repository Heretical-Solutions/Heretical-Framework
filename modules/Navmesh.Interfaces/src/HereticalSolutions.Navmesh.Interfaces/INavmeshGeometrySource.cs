using System.Collections.Generic;

namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// Materialized input for a navmesh build: the triangle geometry to voxelize
	/// plus the off-mesh links to incorporate.
	/// </summary>
	/// <remarks>
	/// Build inputs are enumerated several times during voxelization, so they are
	/// materialized up front.
	/// </remarks>
	public interface INavmeshGeometrySource
	{
		/// <summary>Triangle meshes to voxelize, in build space.</summary>
		IReadOnlyList<NavmeshVertexSource> Meshes { get; }

		/// <summary>Off-mesh links to incorporate into the generated navmesh.</summary>
		IReadOnlyList<OffMeshLinkDefinition> OffMeshLinks { get; }
	}
}