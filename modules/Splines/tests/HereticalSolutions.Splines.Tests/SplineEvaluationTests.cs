using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Splines;

using NUnit.Framework;

namespace HereticalSolutions.Splines.Tests
{
	[TestFixture]
	public class SplineEvaluationTests
	{
		private const float TOLERANCE = 1e-4f;

		private static SplineNode Node(float x, float y, float z)
		{
			return new SplineNode { Position = new Vector3(x, y, z) };
		}

		[Test]
		public void EvaluatePosition_AtNodes_PassesThroughNodes()
		{
			var spline = new Spline(
				new[] { Node(0, 0, 0), Node(1, 1, 0), Node(2, 0, 0) },
				false);

			Assert.AreEqual(Vector3.Zero, spline.EvaluatePosition(0f));
			Assert.AreEqual(new Vector3(1, 1, 0), spline.EvaluatePosition(0.5f));
			Assert.AreEqual(new Vector3(2, 0, 0), spline.EvaluatePosition(1f));
		}

		[Test]
		public void EvaluatePosition_LinearTangentMode_IsStraight()
		{
			var a = Node(0, 0, 0);
			a.OutMode = ETangentMode.Linear;
			var b = Node(10, 5, 0);
			b.InMode = ETangentMode.Linear;

			var spline = new Spline(new[] { a, b }, false);

			var mid = spline.EvaluatePosition(0.5f);

			Assert.AreEqual(5f, mid.X, TOLERANCE);
			Assert.AreEqual(2.5f, mid.Y, TOLERANCE);
		}

		[Test]
		public void EvaluatePosition_Hermite_MatchesCubic()
		{
			// Known cubic: p0=(0,0,0), m0=(0,3,0), p1=(1,0,0), m1=(0,-3,0)
			// At u=0.5: h00=0.5, h10=0.125, h01=0.5, h11=-0.125
			// P = 0.5·(0,0,0) + 0.125·(0,3,0) + 0.5·(1,0,0) − 0.125·(0,−3,0)
			//   = (0.5, 0.375+0.375, 0) = (0.5, 0.75, 0)
			var a = new SplineNode
			{
				Position = Vector3.Zero,
				OutTangent = new Vector3(0, 1, 0), // Bezier offset; Hermite = ×3
				OutMode = ETangentMode.Free
			};
			var b = new SplineNode
			{
				Position = new Vector3(1, 0, 0),
				InTangent = new Vector3(0, -1, 0),
				InMode = ETangentMode.Free
			};

			var spline = new Spline(new[] { a, b }, false);

			var mid = spline.EvaluatePosition(0.5f);

			Assert.AreEqual(0.5f, mid.X, TOLERANCE);
			Assert.AreEqual(0.75f, mid.Y, TOLERANCE);
			Assert.AreEqual(0f, mid.Z, TOLERANCE);
		}

		[Test]
		public void EvaluateTangent_Linear_IsNormalizedDirection()
		{
			var a = Node(0, 0, 0);
			a.OutMode = ETangentMode.Linear;
			var b = Node(4, 0, 0);
			b.InMode = ETangentMode.Linear;

			var spline = new Spline(new[] { a, b }, false);

			var tangent = spline.EvaluateTangent(0.5f);

			Assert.AreEqual(1f, tangent.X, TOLERANCE);
			Assert.AreEqual(0f, tangent.Y, TOLERANCE);
		}

		[Test]
		public void DecomposeT_HalfWay_IsSecondSegmentStart()
		{
			var spline = new Spline(
				new[] { Node(0, 0, 0), Node(1, 0, 0), Node(2, 0, 0) },
				false);

			var (seg, u) = spline.DecomposeT(0.5f);

			Assert.AreEqual(1, seg);
			Assert.AreEqual(0f, u, TOLERANCE);
		}

		[Test]
		public void EvaluatePosition_DegenerateSegment_NoNaN()
		{
			// Coincident nodes — must not NaN.
			var spline = new Spline(
				new[] { Node(1, 1, 1), Node(1, 1, 1), Node(2, 2, 2) },
				false);

			var pos = spline.EvaluatePosition(0.25f);

			Assert.IsFalse(float.IsNaN(pos.X));
			Assert.IsFalse(float.IsNaN(pos.Y));
			Assert.IsFalse(float.IsNaN(pos.Z));
		}

		[Test]
		public void ClosedSpline_EndpointsMatch()
		{
			var spline = new Spline(
				new[]
				{
					Node(0, 0, 0), Node(1, 1, 0), Node(2, 0, 0), Node(1, -1, 0)
				},
				true);

			var start = spline.EvaluatePosition(0f);
			var end = spline.EvaluatePosition(1f);

			Assert.AreEqual(start.X, end.X, TOLERANCE);
			Assert.AreEqual(start.Y, end.Y, TOLERANCE);
			Assert.AreEqual(start.Z, end.Z, TOLERANCE);
		}

		[Test]
		public void ClosedSpline_SegmentCount_EqualsNodeCount()
		{
			var spline = new Spline(
				new[] { Node(0, 0, 0), Node(1, 1, 0), Node(2, 0, 0) },
				true);

			Assert.AreEqual(3, spline.SegmentCount);

			var open = new Spline(
				new[] { Node(0, 0, 0), Node(1, 1, 0), Node(2, 0, 0) },
				false);

			Assert.AreEqual(2, open.SegmentCount);
		}
	}
}
