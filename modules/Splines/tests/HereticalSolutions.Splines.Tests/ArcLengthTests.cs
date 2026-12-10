using System.Numerics;

using HereticalSolutions.Splines;

using NUnit.Framework;

namespace HereticalSolutions.Splines.Tests
{
	[TestFixture]
	public class ArcLengthTests
	{
		private const float TOLERANCE = 1e-3f;

		private static SplineNode Node(float x, float y)
		{
			return new SplineNode { Position = new Vector3(x, y, 0) };
		}

		[Test]
		public void Length_StraightLine_IsExact()
		{
			var a = Node(0, 0); a.OutMode = ETangentMode.Linear;
			var b = Node(3, 4); b.InMode = ETangentMode.Linear;

			var spline = new Spline(new[] { a, b }, false);

			Assert.AreEqual(5f, spline.Length, TOLERANCE);
		}

		[Test]
		public void Length_Circle_ApproximatesAnalytic()
		{
			// Approximate a unit circle with 4 nodes (kite). The arc-length
			// table error budget is 0.5%.
			float r = 1f;
			float k = 0.5522847498f; // circle→cubic Bezier handle length

			SplineNode CircleNode(float angle)
			{
				float ca = System.MathF.Cos(angle);
				float sa = System.MathF.Sin(angle);

				// Tangent direction: (-sin, cos) * (k·r); both in/out point
				// forward (convention C2).
				return new SplineNode
				{
					Position = new Vector3(ca * r, sa * r, 0),
					InTangent = new Vector3(-sa, ca, 0) * (k * r),
					OutTangent = new Vector3(-sa, ca, 0) * (k * r),
					InMode = ETangentMode.Free,
					OutMode = ETangentMode.Free
				};
			}

			var spline = new Spline(
				new[]
				{
					CircleNode(0f),
					CircleNode(System.MathF.PI / 2f),
					CircleNode(System.MathF.PI),
					CircleNode(3f * System.MathF.PI / 2f)
				},
				true);

			float expected = 2f * System.MathF.PI * r;

			float error = System.Math.Abs(spline.Length - expected) / expected;

			Assert.Less(error, 0.005f,
				$"Circle length {spline.Length} should be within 0.5% of {expected}");
		}

		[Test]
		public void GetTAtNormalizedDistance_UniformSpacing_EqualArcSteps()
		{
			var spline = new Spline(
				new[] { Node(0, 0), Node(1, 2), Node(3, 1), Node(4, 3) },
				false);

			float totalLength = spline.Length;

			// Sample at 0, 0.25, 0.5, 0.75, 1.0 normalized distance.
			float prevDist = 0f;

			for (int i = 1; i <= 4; i++)
			{
				float nd = i / 4f;
				float t = spline.GetTAtNormalizedDistance(nd);
				float dist = spline.GetDistanceAtT(t);

				float step = dist - prevDist;

				Assert.AreEqual(totalLength / 4f, step, totalLength * 0.02f,
					$"Step {i} should be a quarter of total length");

				prevDist = dist;
			}
		}

		[Test]
		public void GetDistanceAtT_AtOne_EqualsLength()
		{
			var spline = new Spline(
				new[] { Node(0, 0), Node(1, 2), Node(3, 1) },
				false);

			Assert.AreEqual(spline.Length, spline.GetDistanceAtT(1f), TOLERANCE);
		}

		[Test]
		public void ClosestPoint_OnSpline_ReturnsSamePoint()
		{
			var spline = new Spline(
				new[] { Node(0, 0), Node(1, 2), Node(3, 1), Node(4, 3) },
				false);

			var target = spline.EvaluatePosition(0.37f);

			var closest = spline.ClosestPoint(target);

			Assert.Less(Vector3.Distance(closest.Position, target), 0.001f,
				"Closest point to a point on the spline should be ~that point");
		}

		[Test]
		public void ClosestPoint_OffCurve_FindsNearestProjection()
		{
			// Straight line along X; a point above the middle projects to (5,0,0).
			var a = Node(0, 0); a.OutMode = ETangentMode.Linear;
			var b = Node(10, 0); b.InMode = ETangentMode.Linear;

			var spline = new Spline(new[] { a, b }, false);

			var closest = spline.ClosestPoint(new Vector3(5, 3, 0));

			Assert.AreEqual(5f, closest.Position.X, 0.01f);
			Assert.AreEqual(0f, closest.Position.Y, 0.01f);
			Assert.AreEqual(0.5f, closest.NormalizedDistance, 0.02f);
		}
	}
}
