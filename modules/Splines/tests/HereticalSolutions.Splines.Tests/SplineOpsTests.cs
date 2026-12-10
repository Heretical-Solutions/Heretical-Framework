using System.Numerics;

using HereticalSolutions.Splines;

using NUnit.Framework;

namespace HereticalSolutions.Splines.Tests
{
	[TestFixture]
	public class SplineOpsTests
	{
		private const float TOLERANCE = 1e-4f;

		private static SplineNode Node(float x, float y)
		{
			return new SplineNode { Position = new Vector3(x, y, 0) };
		}

		[Test]
		public void InsertNode_PreservesShape()
		{
			// Use Linear tangents so the split segments are exactly preserved
			// (Auto tangents would legitimately reshape neighbours — Auto
			// reacts to the inserted node; that's tested separately).
			var a = Node(0, 0); a.OutMode = ETangentMode.Linear;
			var b = Node(1, 2); b.InMode = ETangentMode.Linear; b.OutMode = ETangentMode.Linear;
			var c = Node(2, 0); c.InMode = ETangentMode.Linear;

			var spline = new Spline(new[] { a, b, c }, false);

			// With linear segments the curve is the polyline (0,0)→(1,2)→(2,0).
			// Point on segment 0 at local 0.5 = (0.5, 1).
			int newIndex = spline.InsertNode(0, 0.5f);

			Assert.AreEqual(1, newIndex);
			Assert.AreEqual(4, spline.NodeCount);

			// The inserted node must be exactly at the linear midpoint.
			var inserted = spline.GetNode(1);

			Assert.AreEqual(0.5f, inserted.Position.X, TOLERANCE);
			Assert.AreEqual(1f, inserted.Position.Y, TOLERANCE);

			// Both halves of the split segment remain on the original line
			// (0,0)→(1,2): y = 2x for x∈[0,1].
			for (float t = 0.0f; t <= 0.5f; t += 0.1f)
			{
				var p = spline.EvaluatePosition(t);

				Assert.AreEqual(2f * p.X, p.Y, 0.01f,
					$"Point at t={t} should stay on the original line");
			}
		}

		[Test]
		public void InsertNode_OnCurvedSegment_PreservesSplitPoint()
		{
			var spline = new Spline(
				new[] { Node(0, 0), Node(1, 2), Node(2, 0) },
				false);

			var before50 = spline.EvaluatePosition(0.5f);

			// Split segment 0 at its midpoint.
			spline.InsertNode(0, 0.5f);

			// The exact split point must still lie on the curve (de Casteljau
			// is shape-preserving at the split location).
			var cp = spline.ClosestPoint(before50);

			Assert.Less(Vector3.Distance(cp.Position, before50), 0.01f,
				"Split point must remain on the curve after insertion");
		}

		[Test]
		public void RemoveNode_NeverBelowTwo()
		{
			var spline = new Spline(
				new[] { Node(0, 0), Node(1, 0) },
				false);

			spline.RemoveNode(0);

			Assert.AreEqual(2, spline.NodeCount);
		}

		[Test]
		public void SetClosed_TogglesLoop()
		{
			var spline = new Spline(
				new[] { Node(0, 0), Node(1, 1), Node(2, 0) },
				false);

			Assert.AreEqual(2, spline.SegmentCount);

			spline.SetClosed(true);

			Assert.AreEqual(3, spline.SegmentCount);

			var start = spline.EvaluatePosition(0f);
			var end = spline.EvaluatePosition(1f);

			Assert.AreEqual(start.X, end.X, TOLERANCE);
		}

		[Test]
		public void Version_BumpsOnEdit()
		{
			var spline = new Spline(
				new[] { Node(0, 0), Node(1, 0) },
				false);

			uint v0 = spline.Version;

			spline.SetNodePosition(0, new Vector3(5, 5, 0));

			Assert.Greater(spline.Version, v0);
		}

		[Test]
		public void GetBounds_EnclosesNodes()
		{
			var spline = new Spline(
				new[] { Node(-2, 3), Node(5, -1), Node(0, 4) },
				false);

			var bounds = spline.GetBounds();

			Assert.LessOrEqual(bounds.Min.X, -2f);
			Assert.GreaterOrEqual(bounds.Max.X, 5f);
			Assert.LessOrEqual(bounds.Min.Y, -1f);
			Assert.GreaterOrEqual(bounds.Max.Y, 4f);
		}
	}
}
