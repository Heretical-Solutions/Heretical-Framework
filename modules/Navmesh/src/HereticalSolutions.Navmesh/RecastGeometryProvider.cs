using System.Collections.Generic;

using DotRecast.Core.Numerics;
using DotRecast.Recast;
using DotRecast.Recast.Geom;

namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// <see cref="IRcInputGeomProvider"/> adapter over a materialized
	/// <see cref="INavmeshGeometrySource"/>.
	/// </summary>
	/// <remarks>
	/// Exposes every <see cref="NavmeshVertexSource"/> as its own
	/// <see cref="RcTriMesh"/> so the build can rasterize each source with its
	/// own area id (the rasterizer applies the build config's area modification
	/// per provider mesh). Off-mesh links are forwarded as native
	/// <see cref="RcOffMeshConnection"/> entries.
	/// </remarks>
	internal sealed class RecastGeometryProvider : IRcInputGeomProvider
	{
		private readonly List<RcTriMesh> _meshes = new List<RcTriMesh>();

		// Area id per source mesh, parallel to _meshes.
		private readonly List<int> _meshAreas = new List<int>();

		private readonly List<RcOffMeshConnection> _offMeshConnections = new List<RcOffMeshConnection>();

		private readonly RcVec3f _boundsMin;

		private readonly RcVec3f _boundsMax;

		public RecastGeometryProvider(
			INavmeshGeometrySource source,
			NavmeshBounds bounds)
		{
			foreach (var mesh in source.Meshes)
			{
				var vertices = new float[mesh.Vertices.Length * 3];

				for (int i = 0; i < mesh.Vertices.Length; i++)
				{
					var v = mesh.Vertices[i];
					vertices[i * 3] = v.X;
					vertices[i * 3 + 1] = v.Y;
					vertices[i * 3 + 2] = v.Z;
				}

				_meshes.Add(new RcTriMesh(vertices, mesh.Triangles));
				_meshAreas.Add(mesh.Area);
			}

			foreach (var link in source.OffMeshLinks)
			{
				_offMeshConnections.Add(new RcOffMeshConnection(
					new RcVec3f(link.Start.X, link.Start.Y, link.Start.Z),
					new RcVec3f(link.End.X, link.End.Y, link.End.Z),
					link.Radius,
					link.Bidirectional,
					link.Area,
					NavmeshAreaFlags.ToFlag(link.Area)));
			}

			// The build bounds are authoritative — a source mesh may extend past
			// them and Recast clips to the tile bounds.
			_boundsMin = new RcVec3f(bounds.Min.X, bounds.Min.Y, bounds.Min.Z);
			_boundsMax = new RcVec3f(bounds.Max.X, bounds.Max.Y, bounds.Max.Z);
		}

		/// <summary>Per-source meshes in the same order as the geometry source.</summary>
		public IReadOnlyList<RcTriMesh> SourceMeshes => _meshes;

		/// <summary>Area id per source mesh, parallel to <see cref="SourceMeshes"/>.</summary>
		public IReadOnlyList<int> MeshAreas => _meshAreas;

		public RcTriMesh GetMesh() => _meshes.Count > 0 ? _meshes[0] : new RcTriMesh(new float[0], new int[0]);

		public RcVec3f GetMeshBoundsMin() => _boundsMin;

		public RcVec3f GetMeshBoundsMax() => _boundsMax;

		public IEnumerable<RcTriMesh> Meshes() => _meshes;

		public void AddConvexVolume(RcConvexVolume convexVolume)
		{
			// Convex volumes are not supported by this build; the method is
			// required by the interface.
		}

		public IList<RcConvexVolume> ConvexVolumes() => new List<RcConvexVolume>();

		public List<RcOffMeshConnection> GetOffMeshConnections() => _offMeshConnections;

		public void AddOffMeshConnection(RcVec3f start, RcVec3f end, float radius, bool bidir, int area, int flags)
		{
			_offMeshConnections.Add(new RcOffMeshConnection(start, end, radius, bidir, area, flags));
		}

		public void RemoveOffMeshConnections(System.Predicate<RcOffMeshConnection> filter)
		{
			_offMeshConnections.RemoveAll(filter);
		}
	}
}