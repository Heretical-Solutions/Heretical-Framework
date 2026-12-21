using System;

using System.Numerics;

using HereticalSolutions.Animation.Curves;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Curves
{
	[TestFixture]
	public class CurveContinuityTests
	{
		private const float TOLERANCE = 1e-5f;

		[Test]
		public void QuaternionNeighborhood_AlternatingHemisphere_DotsBecomeNonNegative()
		{
			// Keys alternate hemisphere: each consecutive dot starts negative.
			var curve = new QuatCurve();

			Quaternion a =
				Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4f);

			curve.AddKey(new QuatKey(0f, Quaternion.Identity, ETangentMode.Free));
			curve.AddKey(new QuatKey(1f, Negate(a), ETangentMode.Free));
			curve.AddKey(new QuatKey(2f, Quaternion.Identity, ETangentMode.Free));
			curve.AddKey(new QuatKey(3f, Negate(a), ETangentMode.Free));

			CurveContinuity.EnforceQuaternionNeighborhood(curve);

			for (int i = 1; i < curve.KeyCount; i++)
			{
				float dot = Quaternion.Dot(
					curve.GetKey(i - 1).Value,
					curve.GetKey(i).Value);

				Assert.GreaterOrEqual(dot, 0f, $"dot({i - 1},{i})");
			}
		}

		[Test]
		public void QuaternionNeighborhood_EvaluationTakesShortPath()
		{
			// Same curve evaluated before/after enforcement: the evaluated
			// rotation must be identical (sign flip is value-preserving) and
			// must take the short path (no long-path spin dip).
			Quaternion halfTurn =
				Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f);

			var curve = new QuatCurve();
			curve.AddKey(new QuatKey(0f, Quaternion.Identity, ETangentMode.Free));
			curve.AddKey(new QuatKey(1f, Negate(halfTurn), ETangentMode.Free));

			Quaternion before = CurveEvaluator.Evaluate(curve, 0.5f);

			CurveContinuity.EnforceQuaternionNeighborhood(curve);

			Quaternion after = CurveEvaluator.Evaluate(curve, 0.5f);

			Vector3 rotatedBefore = Vector3.Transform(Vector3.UnitX, before);
			Vector3 rotatedAfter = Vector3.Transform(Vector3.UnitX, after);

			// Both take the short path to the 45° midpoint.
			Assert.AreEqual(0.70710678f, rotatedBefore.X, 1e-4f);
			Assert.AreEqual(-0.70710678f, rotatedBefore.Z, 1e-4f);
			Assert.AreEqual(rotatedBefore.X, rotatedAfter.X, 1e-4f);
			Assert.AreEqual(rotatedBefore.Y, rotatedAfter.Y, 1e-4f);
			Assert.AreEqual(rotatedBefore.Z, rotatedAfter.Z, 1e-4f);
		}

		[Test]
		public void QuaternionNeighborhood_IsValuePreserving()
		{
			// Flipping a quaternion's sign must not change the rotation it
			// represents.
			Quaternion a =
				Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4f);

			var curve = new QuatCurve();
			curve.AddKey(new QuatKey(0f, Quaternion.Identity, ETangentMode.Free));
			curve.AddKey(new QuatKey(1f, Negate(a), ETangentMode.Free));

			CurveContinuity.EnforceQuaternionNeighborhood(curve);

			Vector3 rotated = Vector3.Transform(Vector3.UnitX, curve.GetKey(1).Value);
			Vector3 expected = Vector3.Transform(Vector3.UnitX, a);

			Assert.AreEqual(expected.X, rotated.X, TOLERANCE);
			Assert.AreEqual(expected.Y, rotated.Y, TOLERANCE);
			Assert.AreEqual(expected.Z, rotated.Z, TOLERANCE);
		}

		[Test]
		public void EulerUnroll_RemovesWrapJumps()
		{
			// Angles crossing the ±180° seam must unwrap to a continuous
			// slope: 170, 190, 350, 370, 20.
			var x = new FloatCurveT();
			x.AddKey(FloatKey.Auto(0f, 170f));
			x.AddKey(FloatKey.Auto(1f, -170f));
			x.AddKey(FloatKey.Auto(2f, -10f));
			x.AddKey(FloatKey.Auto(3f, 10f));
			x.AddKey(FloatKey.Auto(4f, 380f));

			CurveContinuity.EnforceEulerUnroll(x, null, null);

			Assert.AreEqual(170f, x.GetKey(0).Value, TOLERANCE);
			Assert.AreEqual(190f, x.GetKey(1).Value, TOLERANCE);
			Assert.AreEqual(350f, x.GetKey(2).Value, TOLERANCE);
			Assert.AreEqual(370f, x.GetKey(3).Value, TOLERANCE);
			Assert.AreEqual(380f, x.GetKey(4).Value, TOLERANCE);
		}

		[Test]
		public void EulerUnroll_ThreeAxes_Independent()
		{
			var x = new FloatCurveT();
			x.AddKey(FloatKey.Auto(0f, 170f));
			x.AddKey(FloatKey.Auto(1f, -170f));

			var y = new FloatCurveT();
			y.AddKey(FloatKey.Auto(0f, 0f));
			y.AddKey(FloatKey.Auto(1f, 359f));

			var z = new FloatCurveT();
			z.AddKey(FloatKey.Auto(0f, -10f));
			z.AddKey(FloatKey.Auto(1f, 10f));

			CurveContinuity.EnforceEulerUnroll(x, y, z);

			Assert.AreEqual(190f, x.GetKey(1).Value, TOLERANCE);
			Assert.AreEqual(-1f, y.GetKey(1).Value, TOLERANCE);
			Assert.AreEqual(10f, z.GetKey(1).Value, TOLERANCE);
		}

		private static Quaternion Negate(Quaternion q)
		{
			return new Quaternion(-q.X, -q.Y, -q.Z, -q.W);
		}
	}
}
