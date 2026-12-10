using System.Numerics;

using HereticalSolutions.Splines;

using NUnit.Framework;

namespace HereticalSolutions.Splines.Tests
{
	[TestFixture]
	public class FrameAndCurvatureTests
	{
		private const float TOLERANCE = 1e-3f;

		private static SplineNode Node(float x, float y, float z)
		{
			return new SplineNode { Position = new Vector3(x, y, z) };
		}

		[Test]
		public void Curvature_OfCircle_IsOneOverRadius()
		{
			float r = 2f;
			float k = 0.5522847498f;

			SplineNode CircleNode(float angle)
			{
				float ca = System.MathF.Cos(angle);
				float sa = System.MathF.Sin(angle);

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
					CircleNode(0f), CircleNode(System.MathF.PI/2f),
					CircleNode(System.MathF.PI), CircleNode(3f*System.MathF.PI/2f)
				},
				true);

			// Sample curvature at several points; should average near 1/r.
			float expected = 1f / r;

			float sum = 0f;
			int n = 16;
			for (int i = 0; i < n; i++)
			{
				sum += spline.EvaluateCurvature(i / (float)n);
			}

			float mean = sum / n;

			Assert.AreEqual(expected, mean, expected * 0.05f,
				"Mean curvature of a Bezier circle should be ~1/r");
		}

		[Test]
		public void Sample_FramesAreOrthonormal()
		{
			var spline = new Spline(
				new[] { Node(0, 0, 0), Node(1, 2, 1), Node(3, 1, 2), Node(4, 3, 0) },
				false);

			for (float t = 0f; t <= 1.001f; t += 0.1f)
			{
				var s = spline.Sample(t);

				float dotTN = Vector3.Dot(s.Tangent, s.Normal);
				float dotTB = Vector3.Dot(s.Tangent, s.Binormal);
				float dotNB = Vector3.Dot(s.Normal, s.Binormal);

				Assert.AreEqual(0f, dotTN, 0.01f, $"T·N at t={t}");
				Assert.AreEqual(0f, dotTB, 0.01f, $"T·B at t={t}");
				Assert.AreEqual(0f, dotNB, 0.01f, $"N·B at t={t}");

				Assert.AreEqual(1f, s.Tangent.Length(), 0.01f, $"|T| at t={t}");
				Assert.AreEqual(1f, s.Normal.Length(), 0.01f, $"|N| at t={t}");
			}
		}

		[Test]
		public void Sample_ClosedLoop_FramesContinuousAcrossSeam()
		{
			var spline = new Spline(
				new[]
				{
					Node(0, 0, 0), Node(2, 1, 0), Node(2, 2, 1), Node(0, 1, 1)
				},
				true);

			var sStart = spline.Sample(0f);
			var sEnd = spline.Sample(0.999f);

			// Normals should be close across the seam (no twist flip).
			float dotN = Vector3.Dot(sStart.Normal, sEnd.Normal);

			Assert.Greater(dotN, 0.8f,
				$"Normal should be continuous across the loop seam (dot={dotN})");
		}

		[Test]
		public void Sample_NormalizedDistance_RespectsArcLength()
		{
			var spline = new Spline(
				new[] { Node(0, 0, 0), Node(1, 3, 0), Node(4, 3, 0), Node(5, 0, 0) },
				false);

			var s0 = spline.SampleAtNormalizedDistance(0f);
			var sHalf = spline.SampleAtNormalizedDistance(0.5f);
			var s1 = spline.SampleAtNormalizedDistance(1f);

			Assert.AreEqual(0f, s0.NormalizedDistance, TOLERANCE);
			Assert.AreEqual(0.5f, sHalf.NormalizedDistance, 0.02f);
			Assert.AreEqual(1f, s1.NormalizedDistance, TOLERANCE);
		}

		[Test]
		public void Sample_RollChannel_Interpolates()
		{
			var a = Node(0, 0, 0); a.Roll = 0f;
			var b = Node(2, 0, 0); b.Roll = System.MathF.PI; // 180°

			var spline = new Spline(new[] { a, b }, false);

			var sMid = spline.Sample(0.5f);

			Assert.AreEqual(System.MathF.PI / 2f, sMid.Roll, 0.02f);
		}
	}
}
