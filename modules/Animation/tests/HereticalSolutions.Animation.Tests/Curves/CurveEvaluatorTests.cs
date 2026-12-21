using System;

using System.Numerics;

using HereticalSolutions.Animation.Curves;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Curves
{
	[TestFixture]
	public class CurveEvaluatorTests
	{
		private const float TOLERANCE = 1e-5f;

		#region Hermite analytic fixtures

		// Analytic Hermite fixture, computed by hand from the basis:
		//   h00 = 2u³ − 3u² + 1
		//   h10 = u³ − 2u² + u
		//   h01 = −2u³ + 3u²
		//   h11 = u³ − u²
		//
		// Keys: t=0 v=0 outT=1 (slope, value/sec); t=1 v=2 inT=−1.
		// Tangents are slopes, so m0 = outT·dt = 1, m1 = inT·dt = −1.
		//
		// u=0.25:  h00=0.84375, h10=0.140625, h01=0.15625, h11=−0.046875
		//   → 0.84375·0 + 0.140625·1 + 0.15625·2 − 0.046875·(−1) = 0.5
		// u=0.5:   h00=0.5, h10=0.125, h01=0.5, h11=−0.125
		//   → 0·0.5 + 0.125·1 + 2·0.5 − 0.125·(−1) = 1.25
		// u=0.75:  h00=0.15625, h10=0.046875, h01=0.84375, h11=−0.140625
		//   → 0.15625·0 + 0.046875·1 + 0.84375·2 − 0.140625·(−1) = 1.875

		private static FloatCurveT HermiteFixture()
		{
			var curve = new FloatCurveT();

			curve.AddKey(new FloatKey(0f, 0f, 0f, 1f, ETangentMode.Free));
			curve.AddKey(new FloatKey(1f, 2f, -1f, 0f, ETangentMode.Free));

			return curve;
		}

		[Test]
		public void Evaluate_HermiteSegment_MatchesAnalyticBasis_AtQuarter()
		{
			var curve = HermiteFixture();

			Assert.AreEqual(0.5f, CurveEvaluator.Evaluate(curve, 0.25f), TOLERANCE);
		}

		[Test]
		public void Evaluate_HermiteSegment_MatchesAnalyticBasis_AtHalf()
		{
			var curve = HermiteFixture();

			Assert.AreEqual(1.25f, CurveEvaluator.Evaluate(curve, 0.5f), TOLERANCE);
		}

		[Test]
		public void Evaluate_HermiteSegment_MatchesAnalyticBasis_AtThreeQuarters()
		{
			var curve = HermiteFixture();

			Assert.AreEqual(1.875f, CurveEvaluator.Evaluate(curve, 0.75f), TOLERANCE);
		}

		[Test]
		public void Evaluate_TangentsAreScaledBySegmentDuration()
		{
			// Same slopes on a 4-second segment: m0 = 1·4 = 4, m1 = −1·4 = −4.
			// u=0.5: 0.5·0 + 0.125·4 + 0.5·2 − 0.125·(−4) = 2.
			var curve = new FloatCurveT();

			curve.AddKey(new FloatKey(0f, 0f, 0f, 1f, ETangentMode.Free));
			curve.AddKey(new FloatKey(4f, 2f, -1f, 0f, ETangentMode.Free));

			Assert.AreEqual(2f, CurveEvaluator.Evaluate(curve, 2f), TOLERANCE);
		}

		#endregion

		#region Empty / single key / clamping

		[Test]
		public void Evaluate_EmptyCurve_ReturnsZero()
		{
			var curve = new FloatCurveT();

			Assert.AreEqual(0f, CurveEvaluator.Evaluate(curve, 0.5f));
			Assert.AreEqual(0f, CurveEvaluator.Evaluate(curve, -10f));
		}

		[Test]
		public void Evaluate_SingleKey_ReturnsValueEverywhere()
		{
			var curve = new FloatCurveT();
			curve.AddKey(new FloatKey(2f, 7f, 0f, 0f, ETangentMode.Free));

			Assert.AreEqual(7f, CurveEvaluator.Evaluate(curve, -5f));
			Assert.AreEqual(7f, CurveEvaluator.Evaluate(curve, 2f));
			Assert.AreEqual(7f, CurveEvaluator.Evaluate(curve, 100f));
		}

		[Test]
		public void Evaluate_BeforeFirst_AndAfterLast_Clamp()
		{
			var curve = HermiteFixture();

			Assert.AreEqual(0f, CurveEvaluator.Evaluate(curve, -0.5f));
			Assert.AreEqual(2f, CurveEvaluator.Evaluate(curve, 1.5f));
		}

		[Test]
		public void Evaluate_EmptyQuatCurve_ReturnsIdentity()
		{
			var curve = new QuatCurve();

			var result = CurveEvaluator.Evaluate(curve, 0.5f);

			Assert.AreEqual(Quaternion.Identity.X, result.X, TOLERANCE);
			Assert.AreEqual(Quaternion.Identity.Y, result.Y, TOLERANCE);
			Assert.AreEqual(Quaternion.Identity.Z, result.Z, TOLERANCE);
			Assert.AreEqual(Quaternion.Identity.W, result.W, TOLERANCE);
		}

		#endregion

		#region Wrap

		[Test]
		public void Evaluate_Loop_WrapsAroundPositiveBoundary()
		{
			var curve = HermiteFixture();
			curve.Wrap = ECurveWrap.Loop;

			Assert.AreEqual(1.25f, CurveEvaluator.Evaluate(curve, 1.5f), TOLERANCE);
			Assert.AreEqual(0.5f, CurveEvaluator.Evaluate(curve, 2.25f), TOLERANCE);
		}

		[Test]
		public void Evaluate_Loop_WrapsAroundNegativeBoundary()
		{
			var curve = HermiteFixture();
			curve.Wrap = ECurveWrap.Loop;

			// −0.5 maps to 0.5 → same value as Evaluate(0.5) = 1.25.
			Assert.AreEqual(1.25f, CurveEvaluator.Evaluate(curve, -0.5f), TOLERANCE);
		}

		[Test]
		public void Evaluate_Loop_AtExactBoundary_HitsStartValue()
		{
			var curve = HermiteFixture();
			curve.Wrap = ECurveWrap.Loop;

			Assert.AreEqual(0f, CurveEvaluator.Evaluate(curve, 1f), TOLERANCE);
			Assert.AreEqual(0f, CurveEvaluator.Evaluate(curve, 3f), TOLERANCE);
		}

		#endregion

		#region Vector channel parity

		[Test]
		public void Evaluate_Vec3_PerComponentEqualsFloatChannel()
		{
			var vec = new Vec3Curve();
			var fx = new FloatCurveT();
			var fy = new FloatCurveT();
			var fz = new FloatCurveT();

			vec.AddKey(Vec3Key.Auto(0f, new Vector3(0f, 1f, 2f)));
			vec.AddKey(Vec3Key.Auto(1f, new Vector3(2f, -1f, 0f)));
			vec.AddKey(Vec3Key.Auto(2f, new Vector3(4f, 3f, -2f)));

			fx.AddKey(FloatKey.Auto(0f, 0f));
			fx.AddKey(FloatKey.Auto(1f, 2f));
			fx.AddKey(FloatKey.Auto(2f, 4f));

			fy.AddKey(FloatKey.Auto(0f, 1f));
			fy.AddKey(FloatKey.Auto(1f, -1f));
			fy.AddKey(FloatKey.Auto(2f, 3f));

			fz.AddKey(FloatKey.Auto(0f, 2f));
			fz.AddKey(FloatKey.Auto(1f, 0f));
			fz.AddKey(FloatKey.Auto(2f, -2f));

			for (int i = 0; i <= 20; i++)
			{
				float t = 2f * i / 20f;

				Vector3 v = CurveEvaluator.Evaluate(vec, t);

				Assert.AreEqual(CurveEvaluator.Evaluate(fx, t), v.X, TOLERANCE);
				Assert.AreEqual(CurveEvaluator.Evaluate(fy, t), v.Y, TOLERANCE);
				Assert.AreEqual(CurveEvaluator.Evaluate(fz, t), v.Z, TOLERANCE);
			}
		}

		#endregion

		#region Quaternion nlerp

		[Test]
		public void Evaluate_Quat_NlerpBetweenIdentities()
		{
			var curve = new QuatCurve();
			curve.AddKey(new QuatKey(0f, Quaternion.Identity, ETangentMode.Free));
			curve.AddKey(new QuatKey(1f, Quaternion.Identity, ETangentMode.Free));

			var result = CurveEvaluator.Evaluate(curve, 0.5f);

			Assert.AreEqual(0f, result.X, TOLERANCE);
			Assert.AreEqual(0f, result.Y, TOLERANCE);
			Assert.AreEqual(0f, result.Z, TOLERANCE);
			Assert.AreEqual(1f, result.W, TOLERANCE);
		}

		[Test]
		public void Evaluate_Quat_HalfwayNlerp_IsHalfAngle()
		{
			// Axis-angle fixture: identity → 90° about Y. The symmetric
			// nlerp midpoint equals the 45° rotation exactly.
			Quaternion halfTurn =
				Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f);

			var curve = new QuatCurve();
			curve.AddKey(new QuatKey(0f, Quaternion.Identity, ETangentMode.Free));
			curve.AddKey(new QuatKey(1f, halfTurn, ETangentMode.Free));

			Quaternion result = CurveEvaluator.Evaluate(curve, 0.5f);

			Vector3 rotated = Vector3.Transform(Vector3.UnitX, result);

			// 45° about Y takes +X to (cos45°, 0, −sin45°).
			Assert.AreEqual(0.70710678f, rotated.X, 1e-4f);
			Assert.AreEqual(0f, rotated.Y, 1e-4f);
			Assert.AreEqual(-0.70710678f, rotated.Z, 1e-4f);
		}

		[Test]
		public void Evaluate_Quat_SignUnrolledKeys_TakeShortPath()
		{
			// k1 stored negated (opposite hemisphere) — the evaluator must
			// correct the sign and still produce the short-path midpoint.
			Quaternion halfTurn =
				Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f);

			var curve = new QuatCurve();
			curve.AddKey(new QuatKey(0f, Quaternion.Identity, ETangentMode.Free));
			curve.AddKey(new QuatKey(
				1f,
				new Quaternion(-halfTurn.X, -halfTurn.Y, -halfTurn.Z, -halfTurn.W),
				ETangentMode.Free));

			Quaternion result = CurveEvaluator.Evaluate(curve, 0.5f);

			Vector3 rotated = Vector3.Transform(Vector3.UnitX, result);

			Assert.AreEqual(0.70710678f, rotated.X, 1e-4f);
			Assert.AreEqual(-0.70710678f, rotated.Z, 1e-4f);
		}

		#endregion
	}
}
