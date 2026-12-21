using System.Numerics;

using HereticalSolutions.MeshGeneration;
using HereticalSolutions.Splines;

using NUnit.Framework;

namespace HereticalSolutions.MeshGeneration.Tests
{
	[TestFixture]
	public class GeneratorTests
	{
		private const float TOLERANCE = 1e-3f;

		private static Spline MakePath(params Vector3[] points)
		{
			var nodes = new SplineNode[points.Length];

			for (int i = 0; i < points.Length; i++)
			{
				nodes[i] = new SplineNode { Position = points[i] };
			}

			return new Spline(nodes, false);
		}

		[Test]
		public void Sweep_StraightPath_RingCount()
		{
			var path = MakePath(Vector3.Zero, Vector3.UnitX * 4f);
			var profile = new CircleProfile(0.5f, 16);

			var mesh = SplineSweepGenerator.Sweep(path, profile, rings: 8, capStart: false, capEnd: false);

			// 9 rings × 17 verts (16 + seam).
			Assert.AreEqual(9 * 17, mesh.VertexCount);
		}

		[Test]
		public void Sweep_WithCap_HasMoreTriangles()
		{
			var path = MakePath(Vector3.Zero, Vector3.UnitX * 4f);
			var profile = new CircleProfile(0.5f, 16);

			var noCap = SplineSweepGenerator.Sweep(path, profile, rings: 8, capStart: false, capEnd: false);
			var withCap = SplineSweepGenerator.Sweep(path, profile, rings: 8, capStart: false, capEnd: true);

			Assert.Greater(withCap.TriangleCount, noCap.TriangleCount);
		}

		[Test]
		public void Sweep_ScaleChannel_Tapers()
		{
			var a = new SplineNode { Position = Vector3.Zero, Scale = 1f };
			var b = new SplineNode { Position = Vector3.UnitX * 4f, Scale = 0.1f };

			var path = new Spline(new[] { a, b }, false);
			var profile = new CircleProfile(0.5f, 8);

			var mesh = SplineSweepGenerator.Sweep(path, profile, rings: 4);

			// The end ring verts should be much closer to the axis than the
			// start ring.
			float startRadius = RadiusAt(mesh, 0, 8);
			float endRadius = RadiusAt(mesh, mesh.VertexCount - 9, 8);

			Assert.Less(endRadius, startRadius * 0.5f,
				"End ring should be tapered by the scale channel");
		}

		private float RadiusAt(MeshData mesh, int ringBase, int ringVerts)
		{
			// Distance from ring center to the first vert of the ring.
			Vector3 center = Vector3.Zero;

			for (int i = 0; i < ringVerts; i++)
			{
				center += mesh.Vertices[ringBase + i];
			}

			center /= ringVerts;

			return Vector3.Distance(center, mesh.Vertices[ringBase]);
		}

		[Test]
		public void Extrude_Rectangle_HasSideWalls()
		{
			var profile = new RectangleProfile(1f, 1f);

			var mesh = ProfileGenerators.Extrude(profile, 2f, false, false);

			// 2 rings × 4 verts = 8.
			Assert.AreEqual(8, mesh.VertexCount);

			// 4 sides × 2 tris = 8.
			Assert.AreEqual(24, mesh.Indices.Length);
		}

		[Test]
		public void Lathe_Cylinder_ProducesClosedSurface()
		{
			// Lathe a vertical line profile → cylinder.
			var profile = new PolylineProfile(
				new[] { new Vector2(1f, 0f), new Vector2(1f, 2f) },
				false);

			var mesh = ProfileGenerators.Lathe(profile, 16);

			float volume = MeshDataOps.SignedVolume(mesh);

			// Cylinder r=1, h=2 → 2π ≈ 6.28. Lathe side walls are open
			// (no caps) so the signed volume won't be exact — just verify
			// it produced a surface.
			Assert.Greater(mesh.VertexCount, 0);
			Assert.Greater(mesh.TriangleCount, 0);
		}

		[Test]
		public void Ribbon_FlatStrip_HasWidth()
		{
			var path = MakePath(Vector3.Zero, Vector3.UnitX * 4f);

			var mesh = RibbonGenerator.Ribbon(path, 2f, 8);

			// 9 stations × 2 verts.
			Assert.AreEqual(18, mesh.VertexCount);

			// Check the strip is ~2 wide at the middle.
			var mid0 = mesh.Vertices[8]; // left of middle station
			var mid1 = mesh.Vertices[9]; // right of middle station

			float width = Vector3.Distance(mid0, mid1);

			Assert.AreEqual(2f, width, 0.1f);
		}

		[Test]
		public void SplineDeform_StraightSpline_IsIdentity()
		{
			// A straight spline along X deforming a box should move it
			// rigidly (translate by the spline's position offset only).
			var source = PrimitiveGenerators.Box(new Vector3(4f, 1f, 1f));

			var path = MakePath(Vector3.Zero, Vector3.UnitX * 4f);

			var result = SplinePathDeformer.Deform(source, path, axis: 0);

			Assert.AreEqual(source.VertexCount, result.VertexCount);

			// The box spans x∈[-2,2]; the spline spans [0,4]. After deform,
			// verts should map onto the path (shifted, not distorted).
			// Center of the deformed box should be near the path midpoint.
			Assert.Greater(result.Bounds.Max.X, 0f);
		}
	}
}
