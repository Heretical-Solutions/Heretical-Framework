using System.Numerics;

using HereticalSolutions.Math;
using HereticalSolutions.MeshGeneration;

using NUnit.Framework;

namespace HereticalSolutions.MeshGeneration.Tests
{
	[TestFixture]
	public class DeformerTests
	{
		private const float TOLERANCE = 1e-3f;

		[Test]
		public void Lattice_ZeroOffsets_Identity()
		{
			var source = PrimitiveGenerators.Box(Vector3.One * 2f);

			var lattice = new Lattice(2, 2, 2, source.Bounds);

			var result = LatticeDeformer.Apply(source, lattice, cubic: false);

			for (int i = 0; i < source.VertexCount; i++)
			{
				Assert.AreEqual(source.Vertices[i].X, result.Vertices[i].X, TOLERANCE);
				Assert.AreEqual(source.Vertices[i].Y, result.Vertices[i].Y, TOLERANCE);
				Assert.AreEqual(source.Vertices[i].Z, result.Vertices[i].Z, TOLERANCE);
			}
		}

		[Test]
		public void Lattice_UniformOffset_Translates()
		{
			var source = PrimitiveGenerators.Box(Vector3.One * 2f);

			var lattice = new Lattice(2, 2, 2, source.Bounds);

			var offset = new Vector3(1f, 0f, 0f);

			for (int x = 0; x < 2; x++)
			for (int y = 0; y < 2; y++)
			for (int z = 0; z < 2; z++)
			{
				lattice.SetHandleOffset(x, y, z, offset);
			}

			var result = LatticeDeformer.Apply(source, lattice, cubic: false);

			// All verts shifted by the offset (box spans x∈[-1,1] → [0,2]).
			foreach (var v in result.Vertices)
			{
				Assert.GreaterOrEqual(v.X, 0f - 1e-4f, "All verts should shift +X");
			}

			// The rightmost verts should now be at x≈2.
			float maxX = float.MinValue;
			foreach (var v in result.Vertices) maxX = System.Math.Max(maxX, v.X);
			Assert.AreEqual(2f, maxX, 0.01f);
		}

		[Test]
		public void Lattice_CubicVsLinear_Differ()
		{
			var source = PrimitiveGenerators3D.UVSphere(1f, 8, 16);

			// Resolution 4 per axis is the minimum for a full cubic window.
			var lattice = new Lattice(4, 4, 4, source.Bounds);

			// Push an interior handle (index 1, inside the 4-handle window).
			lattice.SetHandleOffset(1, 1, 1, new Vector3(0.5f, 0, 0));

			var linear = LatticeDeformer.Apply(source, lattice, cubic: false);
			var cubic = LatticeDeformer.Apply(source, lattice, cubic: true);

			// The two interpolation modes should produce different results
			// near the center handle.
			bool differ = false;

			for (int i = 0; i < source.VertexCount; i++)
			{
				if (Vector3.Distance(linear.Vertices[i], cubic.Vertices[i]) > 1e-4f)
				{
					differ = true;
					break;
				}
			}

			Assert.IsTrue(differ, "Cubic and trilinear interpolation should differ");
		}

		[Test]
		public void SplineDeform_CurvedPath_BendsMesh()
		{
			// A tall box (Y axis) bent along a quarter-circle in the XY plane.
			var source = PrimitiveGenerators.Box(new Vector3(0.5f, 4f, 0.5f));

			// Quarter circle: (0,0,0) → (1,1,0) → (2,2,0)… approximately.
			var nodes = new[]
			{
				new Splines.SplineNode { Position = new Vector3(0, 0, 0) },
				new Splines.SplineNode { Position = new Vector3(1, 1, 0) },
				new Splines.SplineNode { Position = new Vector3(2, 2, 0) }
			};

			var path = new Splines.Spline(nodes, false);

			var result = SplinePathDeformer.Deform(source, path, axis: 1);

			// The top of the box should now be displaced in X (bent).
			float topX = float.MinValue;
			float topY = float.MinValue;

			foreach (var v in result.Vertices)
			{
				if (v.Y > topY)
				{
					topY = v.Y;
					topX = v.X;
				}
			}

			Assert.Greater(topX, 0.5f,
				"Top of the box should bend in +X along the curved path");
		}
	}
}
