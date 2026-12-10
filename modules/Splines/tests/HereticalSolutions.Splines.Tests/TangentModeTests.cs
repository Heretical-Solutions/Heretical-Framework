using System.Numerics;

using HereticalSolutions.Splines;

using NUnit.Framework;

namespace HereticalSolutions.Splines.Tests
{
	[TestFixture]
	public class TangentModeTests
	{
		private const float TOLERANCE = 1e-4f;

		private static SplineNode Node(float x, float y, ETangentMode mode = ETangentMode.Auto)
		{
			return new SplineNode
			{
				Position = new Vector3(x, y, 0),
				InMode = mode,
				OutMode = mode
			};
		}

		[Test]
		public void Mirrored_InEqualsMinusOut()
		{
			// OutTangent points backward (toward the previous node's side) so
			// that its mirror (the resolved InTangent) points forward — the
			// curve stays C1-smooth through the node.
			var mid = new SplineNode
			{
				Position = new Vector3(1, 1, 0),
				OutTangent = new Vector3(0.5f, -0.3f, 0),
				InMode = ETangentMode.Mirrored,
				OutMode = ETangentMode.Free
			};

			var spline = new Spline(
				new[] { Node(0, 0), mid, Node(2, 0) },
				false);

			// Mirrored: tangent DIRECTION must be continuous across the node.
			var tBefore = spline.EvaluateTangent(0.499f);
			var tAfter = spline.EvaluateTangent(0.501f);

			float dot = Vector3.Dot(
				Vector3.Normalize(tBefore),
				Vector3.Normalize(tAfter));

			Assert.Greater(dot, 0.99f,
				"Tangent direction should be continuous across a Mirrored node");
		}

		[Test]
		public void Aligned_TangentsAreColinear()
		{
			// Convention: In/Out both point forward from the node. In is short
			// (0.3) pointing up-right; Out is colinear but longer (0.9).
			// Aligned keeps Out's length while forcing colinearity → C1 through
			// the node.
			var mid = new SplineNode
			{
				Position = new Vector3(1, 1, 0),
				InTangent = new Vector3(0.3f, 0.3f, 0),
				OutTangent = new Vector3(0.9f, 0.9f, 0), // colinear, longer
				InMode = ETangentMode.Free,
				OutMode = ETangentMode.Aligned
			};

			var spline = new Spline(
				new[] { Node(0, 0), mid, Node(2, 0) },
				false);

			// Aligned out is colinear with in → tangent direction continuous.
			var tBefore = spline.EvaluateTangent(0.499f);
			var tAfter = spline.EvaluateTangent(0.501f);

			float dot = Vector3.Dot(
				Vector3.Normalize(tBefore),
				Vector3.Normalize(tAfter));

			Assert.Greater(dot, 0.99f, "Tangent should be continuous at Aligned node");
		}

		[Test]
		public void Auto_ClosedLoop_EndpointTangentsMatch()
		{
			var spline = new Spline(
				new[]
				{
					Node(0, 0), Node(1, 1), Node(2, 0), Node(1, -1)
				},
				true);

			var tStart = spline.EvaluateTangent(0f);
			var tEnd = spline.EvaluateTangent(1f);

			Assert.AreEqual(tStart.X, tEnd.X, TOLERANCE);
			Assert.AreEqual(tStart.Y, tEnd.Y, TOLERANCE);
			Assert.AreEqual(tStart.Z, tEnd.Z, TOLERANCE);
		}

		[Test]
		public void Auto_OpenSpline_NoNaNAtEnds()
		{
			var spline = new Spline(
				new[] { Node(0, 0), Node(1, 1), Node(2, 0) },
				false);

			var t0 = spline.EvaluateTangent(0f);
			var t1 = spline.EvaluateTangent(1f);

			Assert.IsFalse(float.IsNaN(t0.X));
			Assert.IsFalse(float.IsNaN(t1.X));
		}
	}
}
