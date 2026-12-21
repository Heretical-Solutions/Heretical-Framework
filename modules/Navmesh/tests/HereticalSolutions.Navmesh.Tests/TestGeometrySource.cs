using System.Collections.Generic;

using NUnit.Framework;

using System.Numerics;

namespace HereticalSolutions.Navmesh.Tests
{
	/// <summary>
	/// A test geometry source.
	/// </summary>
	internal sealed class TestGeometrySource : INavmeshGeometrySource
	{
		public IReadOnlyList<NavmeshVertexSource> Meshes { get; set; } = new List<NavmeshVertexSource>();

		public IReadOnlyList<OffMeshLinkDefinition> OffMeshLinks { get; set; } = new List<OffMeshLinkDefinition>();

		public static NavmeshVertexSource Quad(float y, int area, float x0 = -5f, float x1 = 5f, float z0 = -5f, float z1 = 5f)
		{
			return new NavmeshVertexSource
			{
				Vertices = new[]
				{
					new Vector3(x0, y, z0), new Vector3(x1, y, z0),
					new Vector3(x1, y, z1), new Vector3(x0, y, z1),
				},
				Triangles = new[] { 0, 2, 1, 0, 3, 2 },
				Area = area,
			};
		}

		public static NavmeshBounds DefaultBounds =>
			new NavmeshBounds(new Vector3(0f, 1f, 0f), new Vector3(20f, 10f, 20f));
	}
}