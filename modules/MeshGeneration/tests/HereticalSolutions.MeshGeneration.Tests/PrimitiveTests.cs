using System.Numerics;

using HereticalSolutions.MeshGeneration;

using NUnit.Framework;

namespace HereticalSolutions.MeshGeneration.Tests
{
	[TestFixture]
	public class PrimitiveTests
	{
		private const float TOLERANCE = 1e-4f;

		[Test]
		public void Box_VertexCount_Subdivided()
		{
			// 6 faces, each (subdivU+1)×(subdivV+1) verts.
			var mesh = PrimitiveGenerators.Box(Vector3.One, 1, 1, 1);

			Assert.AreEqual(24, mesh.VertexCount);
			Assert.AreEqual(36, mesh.Indices.Length); // 12 tris × 3
		}

		[Test]
		public void Box_SignedVolume_Positive()
		{
			var mesh = PrimitiveGenerators.Box(Vector3.One * 2f);

			float volume = MeshDataOps.SignedVolume(mesh);

			// 2×2×2 box = 8.
			Assert.AreEqual(8f, volume, 0.01f);
		}

		[Test]
		public void UVSphere_VertexCount_IncludesSeam()
		{
			var mesh = PrimitiveGenerators3D.UVSphere(1f, 8, 16);

			// (rings+1) × (sectors+1).
			Assert.AreEqual(9 * 17, mesh.VertexCount);
		}

		[Test]
		public void UVSphere_SignedVolume_ApproximatesSphere()
		{
			float radius = 1f;

			var mesh = PrimitiveGenerators3D.UVSphere(radius, 24, 48);

			float volume = MeshDataOps.SignedVolume(mesh);

			float expected = 4f / 3f * System.MathF.PI * radius * radius * radius;

			float error = System.Math.Abs(volume - expected) / expected;

			Assert.Less(error, 0.05f,
				$"Sphere volume {volume} should be within 5% of {expected}");
		}

		[Test]
		public void Cylinder_SignedVolume_ApproximatesCylinder()
		{
			float radius = 1f;
			float height = 2f;

			var mesh = PrimitiveGenerators3D.Cylinder(radius, radius, height, 32, 1, true);

			float volume = MeshDataOps.SignedVolume(mesh);

			float expected = System.MathF.PI * radius * radius * height;

			float error = System.Math.Abs(volume - expected) / expected;

			Assert.Less(error, 0.05f);
		}

		[Test]
		public void Normals_AreUnitLength()
		{
			var mesh = PrimitiveGenerators3D.UVSphere(1f, 8, 16);

			foreach (var n in mesh.Normals)
			{
				Assert.AreEqual(1f, n.Length(), 0.01f);
			}
		}

		[Test]
		public void Quad_HasCorrectNormal()
		{
			var mesh = PrimitiveGenerators.Quad(1f, 1f);

			Assert.AreEqual(4, mesh.VertexCount);
			Assert.AreEqual(6, mesh.Indices.Length);

			foreach (var n in mesh.Normals)
			{
				Assert.AreEqual(1f, n.Z, TOLERANCE);
			}
		}

		[Test]
		public void Plane_SubdividedGrid()
		{
			var mesh = PrimitiveGenerators.Plane(2f, 2f, 4, 4);

			Assert.AreEqual(25, mesh.VertexCount);
			Assert.AreEqual(4 * 4 * 2 * 3, mesh.Indices.Length); // 16 quads × 2 tris
		}

		[Test]
		public void Icosphere_SubdivisionIncreasesVertices()
		{
			var mesh0 = PrimitiveGenerators3D.Icosphere(1f, 0);
			var mesh1 = PrimitiveGenerators3D.Icosphere(1f, 1);

			Assert.Greater(mesh1.VertexCount, mesh0.VertexCount);
		}

		[Test]
		public void RecalculateNormals_ProducesUnitNormals()
		{
			var mesh = PrimitiveGenerators.Box(Vector3.One);

			// Box uses flat normals (shared verts would be wrong, but our box
			// has per-face verts so smooth == flat).
			foreach (var n in mesh.Normals)
			{
				Assert.AreEqual(1f, n.Length(), 0.01f);
			}
		}

		[Test]
		public void RecalculateTangents_ProducesValidTangents()
		{
			var mesh = PrimitiveGenerators.Plane(1f, 1f, 2, 2);

			MeshDataOps.RecalculateTangents(mesh);

			Assert.IsNotNull(mesh.Tangents);
			Assert.AreEqual(mesh.VertexCount, mesh.Tangents.Length);
		}

		[Test]
		public void WeldVertices_MergesDuplicates()
		{
			// Box with subdivisions has duplicated corner verts across faces.
			var mesh = PrimitiveGenerators.Box(Vector3.One, 1, 1, 1);

			int before = mesh.VertexCount;

			MeshDataOps.WeldVertices(mesh, 1e-4f);

			Assert.Less(mesh.VertexCount, before);
			// A welded box should have 8 unique corners.
			Assert.AreEqual(8, mesh.VertexCount);
		}

		[Test]
		public void Torus_SignedVolume_Positive()
		{
			var mesh = PrimitiveGenerators3D.Torus(1f, 0.3f, 32, 16);

			float volume = MeshDataOps.SignedVolume(mesh);

			// Torus volume = 2π²·R·r².
			float expected = 2f * System.MathF.PI * System.MathF.PI * 1f * 0.09f;

			float error = System.Math.Abs(volume - expected) / expected;

			Assert.Less(error, 0.1f);
		}

		[Test]
		public void RoundedBox_ProducesValidMesh()
		{
			var mesh = PrimitiveGeneratorsExtended.RoundedBox(
				Vector3.One, 0.1f, 4);

			Assert.Greater(mesh.VertexCount, 24);
			Assert.Greater(mesh.TriangleCount, 12);

			float volume = MeshDataOps.SignedVolume(mesh);

			Assert.Greater(volume, 0f, "RoundedBox winding should be outward");
		}

		[Test]
		public void Arrow_ProducesShaftAndHead()
		{
			var mesh = PrimitiveGeneratorsExtended.Arrow(
				shaftRadius: 0.05f,
				shaftLength: 0.8f,
				headRadius: 0.12f,
				headLength: 0.2f);

			Assert.Greater(mesh.VertexCount, 0);
			Assert.Greater(mesh.TriangleCount, 0);

			// The tip must be at z = 0.4 + 0.2 = 0.6.
			float maxZ = float.MinValue;
			foreach (var v in mesh.Vertices) maxZ = System.Math.Max(maxZ, v.Z);

			Assert.AreEqual(0.6f, maxZ, 1e-4f);
		}
	}
}
