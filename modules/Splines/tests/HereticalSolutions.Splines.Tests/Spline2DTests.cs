using System.Numerics;

using HereticalSolutions.Splines;

using NUnit.Framework;

namespace HereticalSolutions.Splines.Tests
{
	[TestFixture]
	public class Spline2DTests
	{
		private const float TOLERANCE = 1e-4f;

		private static SplineNode Node(float x, float y)
		{
			return new SplineNode { Position = new Vector3(x, y, 0) };
		}

		[Test]
		public void Spline2D_XY_ProjectsCorrectly()
		{
			var spline = new Spline2D(
				new[] { Node(0, 0), Node(1, 1), Node(2, 0) },
				false,
				EPlane2D.XY);

			var pos = spline.EvaluatePosition(0.5f);

			Assert.AreEqual(1f, pos.X, TOLERANCE);
			Assert.AreEqual(1f, pos.Y, TOLERANCE);
		}

		private static SplineNode Node2(float x, float y)
		{
			return new SplineNode { Position = new Vector3(x, y, 0) };
		}

		[Test]
		public void Spline2D_XZ_MapsToXZPlane()
		{
			// Nodes authored in plane space: (x, y2d). For XZ the 2D Y maps to Z.
			var a = Node2(0, 0);
			var b = Node2(1, 1);
			var c = Node2(2, 0);

			// Convert plane-space to the XZ embedding before constructing.
			b.Position = new Vector3(1, 0, 1);

			var spline = new Spline2D(new[] { a, b, c }, false, EPlane2D.XZ);

			var inner = spline.InnerSpline.EvaluatePosition(0.5f);

			// XZ plane: Y must be 0, the "2D Y" lives in Z.
			Assert.AreEqual(0f, inner.Y, TOLERANCE);
			Assert.AreEqual(1f, inner.X, TOLERANCE);
			Assert.AreEqual(1f, inner.Z, TOLERANCE);
		}

		[Test]
		public void Spline2D_Normal_IsPerpendicularToTangent()
		{
			var spline = new Spline2D(
				new[] { Node(0, 0), Node(1, 1), Node(2, 0) },
				false);

			var tangent = spline.EvaluateTangent(0.3f);
			var normal = spline.EvaluateNormal(0.3f);

			float dot = Vector2.Dot(
				Vector2.Normalize(tangent),
				Vector2.Normalize(normal));

			Assert.AreEqual(0f, dot, TOLERANCE);
		}

		[Test]
		public void Spline2D_StripZFromInput()
		{
			// A node with Z=5 must be projected to the XY plane.
			var node = Node(1, 2);
			node.Position = new Vector3(1, 2, 5);

			var spline = new Spline2D(new[] { Node(0, 0), node }, false, EPlane2D.XY);

			var pos = spline.EvaluatePosition(1f);

			Assert.AreEqual(1f, pos.X, TOLERANCE);
			Assert.AreEqual(2f, pos.Y, TOLERANCE);
		}
	}
}
