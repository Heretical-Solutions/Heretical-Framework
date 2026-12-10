using System.Numerics;

using HereticalSolutions.Splines;

using NUnit.Framework;

namespace HereticalSolutions.Splines.Tests
{
	[TestFixture]
	public class OpsAndSerializationTests
	{
		private const float TOLERANCE = 1e-4f;

		private static SplineNode Node(float x, float y)
		{
			return new SplineNode { Position = new Vector3(x, y, 0) };
		}

		[Test]
		public void Reverse_PreservesShape()
		{
			var spline = new Spline(
				new[] { Node(0, 0), Node(1, 2), Node(3, 1) },
				false);

			var reversed = SplineOps.Reverse(spline);

			// Same endpoints, swapped.
			Assert.AreEqual(spline.EvaluatePosition(0f).X,
				reversed.EvaluatePosition(1f).X, TOLERANCE);
			Assert.AreEqual(spline.EvaluatePosition(1f).X,
				reversed.EvaluatePosition(0f).X, TOLERANCE);

			// Midpoints match (shape preserved).
			var midA = spline.EvaluatePosition(0.5f);
			var midB = reversed.EvaluatePosition(0.5f);

			Assert.AreEqual(midA.X, midB.X, TOLERANCE);
			Assert.AreEqual(midA.Y, midB.Y, TOLERANCE);
		}

		[Test]
		public void SubSpline_ExtractsRange()
		{
			var spline = new Spline(
				new[] { Node(0, 0), Node(1, 2), Node(2, 0), Node(3, 2) },
				false);

			var sub = SplineOps.SubSpline(spline, 0.25f, 0.75f);

			Assert.GreaterOrEqual(sub.NodeCount, 2);

			// The sub-spline start should be near the original t=0.25 point.
			var subStart = sub.EvaluatePosition(0f);
			var origStart = spline.EvaluatePosition(0.25f);

			Assert.AreEqual(origStart.X, subStart.X, 0.02f);
			Assert.AreEqual(origStart.Y, subStart.Y, 0.02f);
		}

		[Test]
		public void Offset2D_ShiftsByDistance()
		{
			// Straight line along X; offset by +1 should lift it to Y=+1 or -1.
			var a = Node(0, 0); a.OutMode = ETangentMode.Linear;
			var b = Node(4, 0); b.InMode = ETangentMode.Linear;

			var spline = new Spline(new[] { a, b }, false);

			var offset = SplineOps.Offset2D(spline, 1f);

			var pos = offset.EvaluatePosition(0.5f);

			Assert.AreEqual(2f, pos.X, 0.05f);
			Assert.AreEqual(1f, System.Math.Abs(pos.Y), 0.05f);
		}

		[Test]
		public void Serialization_RoundTrip_PreservesSpline()
		{
			var a = Node(0, 0); a.Roll = 0.5f; a.Scale = 1.5f;
			var b = Node(1, 2);
			var c = Node(2, 0); c.InMode = ETangentMode.Linear;

			var spline = new Spline(new[] { a, b, c }, true);

			var dto = SplineSerializer.ToDto(spline);

			var restored = SplineSerializer.FromDto(dto);

			Assert.AreEqual(spline.NodeCount, restored.NodeCount);
			Assert.AreEqual(spline.Closed, restored.Closed);

			var n0 = restored.GetNode(0);
			Assert.AreEqual(0.5f, n0.Roll, TOLERANCE);
			Assert.AreEqual(1.5f, n0.Scale, TOLERANCE);

			// Positions match.
			for (int i = 0; i < spline.NodeCount; i++)
			{
				var orig = spline.GetNode(i);
				var rest = restored.GetNode(i);

				Assert.AreEqual(orig.Position.X, rest.Position.X, TOLERANCE);
				Assert.AreEqual(orig.Position.Y, rest.Position.Y, TOLERANCE);
			}
		}

		[Test]
		public void Resample_ProducesPolyline()
		{
			var spline = new Spline(
				new[] { Node(0, 0), Node(1, 2), Node(2, 0) },
				false);

			var polyline = new System.Collections.Generic.List<Vector3>();

			spline.Resample(8, polyline);

			// 2 segments × 8 subdivs + 1 endpoint = 17.
			Assert.AreEqual(17, polyline.Count);

			Assert.AreEqual(0f, polyline[0].X, TOLERANCE);
			Assert.AreEqual(2f, polyline[polyline.Count - 1].X, TOLERANCE);
		}
	}
}
