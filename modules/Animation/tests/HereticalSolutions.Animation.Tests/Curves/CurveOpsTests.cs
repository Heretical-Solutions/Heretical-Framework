using System;

using System.Numerics;

using HereticalSolutions.Animation.Curves;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Curves
{
	[TestFixture]
	public class CurveOpsTests
	{
		private const float TOLERANCE = 1e-5f;

		#region Translate

		[Test]
		public void TranslateKeys_Float_AddsDeltaToSelectedKeys()
		{
			var curve = new FloatCurveT();
			curve.AddKey(FloatKey.Auto(0f, 0f));
			curve.AddKey(FloatKey.Auto(1f, 1f));
			curve.AddKey(FloatKey.Auto(2f, 0f));

			CurveOps.TranslateKeys(curve, new[] { 0, 2 }, 5f);

			Assert.AreEqual(5f, curve.GetKey(0).Value, TOLERANCE);
			Assert.AreEqual(1f, curve.GetKey(1).Value, TOLERANCE);
			Assert.AreEqual(5f, curve.GetKey(2).Value, TOLERANCE);
		}

		[Test]
		public void TranslateKeys_Quat_PremultipliesDeltaRotation()
		{
			var curve = new QuatCurve();
			curve.AddKey(new QuatKey(0f, Quaternion.Identity, ETangentMode.Free));
			curve.AddKey(new QuatKey(1f, Quaternion.Identity, ETangentMode.Free));

			Quaternion delta =
				Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f);

			CurveOps.TranslateKeys(curve, new[] { 0, 1 }, delta);

			for (int i = 0; i < curve.KeyCount; i++)
			{
				Vector3 rotated =
					Vector3.Transform(Vector3.UnitX, curve.GetKey(i).Value);

				Assert.AreEqual(0f, rotated.X, 1e-4f);
				Assert.AreEqual(0f, rotated.Y, 1e-4f);
				Assert.AreEqual(-1f, rotated.Z, 1e-4f);
			}
		}

		#endregion

		#region Scale about

		[Test]
		public void ScaleKeysAbout_TimesAndValues()
		{
			var curve = new FloatCurveT();
			curve.AddKey(FloatKey.Auto(0f, 1f));
			curve.AddKey(FloatKey.Auto(1f, 2f));
			curve.AddKey(FloatKey.Auto(3f, 4f));

			CurveOps.ScaleKeysAbout(curve, new[] { 1, 2 }, 1f, 2f, 3f);

			// t: 1 + (1−1)·2 = 1; 1 + (3−1)·2 = 5. Values ×3.
			Assert.AreEqual(3, curve.KeyCount);
			Assert.AreEqual(0f, curve.GetKey(0).Time, TOLERANCE);
			Assert.AreEqual(1f, curve.GetKey(1).Time, TOLERANCE);
			Assert.AreEqual(5f, curve.GetKey(2).Time, TOLERANCE);
			Assert.AreEqual(6f, curve.GetKey(1).Value, TOLERANCE);
			Assert.AreEqual(12f, curve.GetKey(2).Value, TOLERANCE);
		}

		[Test]
		public void ScaleKeysAbout_Quat_ValueScaleZero_IsIdentity_One_IsUnchanged()
		{
			Quaternion rot =
				Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f);

			var zero = new QuatCurve();
			zero.AddKey(new QuatKey(0f, rot, ETangentMode.Free));
			zero.AddKey(new QuatKey(1f, rot, ETangentMode.Free));

			CurveOps.ScaleKeysAbout(zero, new[] { 0, 1 }, 0f, 1f, 0f);

			for (int i = 0; i < zero.KeyCount; i++)
			{
				Vector3 rotated =
					Vector3.Transform(Vector3.UnitX, zero.GetKey(i).Value);

				Assert.AreEqual(1f, rotated.X, 1e-4f);
				Assert.AreEqual(0f, rotated.Z, 1e-4f);
			}

			var one = new QuatCurve();
			one.AddKey(new QuatKey(0f, rot, ETangentMode.Free));
			one.AddKey(new QuatKey(1f, rot, ETangentMode.Free));

			CurveOps.ScaleKeysAbout(one, new[] { 0, 1 }, 0f, 1f, 1f);

			for (int i = 0; i < one.KeyCount; i++)
			{
				Vector3 rotated =
					Vector3.Transform(Vector3.UnitX, one.GetKey(i).Value);

				Assert.AreEqual(0f, rotated.X, 1e-4f);
				Assert.AreEqual(-1f, rotated.Z, 1e-4f);
			}
		}

		#endregion

		#region Warp

		[Test]
		public void WarpRange_RemapsKeyTimes()
		{
			var curve = new FloatCurveT();
			curve.AddKey(FloatKey.Auto(0f, 0f));
			curve.AddKey(FloatKey.Auto(1f, 1f));
			curve.AddKey(FloatKey.Auto(2f, 0f));
			curve.AddKey(FloatKey.Auto(3f, 7f));

			CurveOps.WarpRange(curve, 1f, 2f, 2f, 4f);

			// Inside [1,2] → [2,4]; tail after 2 shifts by +2; before 1 unchanged.
			Assert.AreEqual(0f, curve.GetKey(0).Time, TOLERANCE);
			Assert.AreEqual(2f, curve.GetKey(1).Time, TOLERANCE);
			Assert.AreEqual(4f, curve.GetKey(2).Time, TOLERANCE);
			Assert.AreEqual(5f, curve.GetKey(3).Time, TOLERANCE);

			// Values are not moved.
			Assert.AreEqual(0f, curve.GetKey(0).Value, TOLERANCE);
			Assert.AreEqual(1f, curve.GetKey(1).Value, TOLERANCE);
			Assert.AreEqual(0f, curve.GetKey(2).Value, TOLERANCE);
			Assert.AreEqual(7f, curve.GetKey(3).Value, TOLERANCE);
		}

		[Test]
		public void WarpRange_PreservesValuesAtMappedTimes()
		{
			var curve = new FloatCurveT();
			curve.AddKey(FloatKey.Auto(0f, 0f));
			curve.AddKey(FloatKey.Auto(1f, 1f));
			curve.AddKey(FloatKey.Auto(2f, 3f));
			curve.AddKey(FloatKey.Auto(3f, 0f));

			var warped = new FloatCurveT();
			warped.AddKey(FloatKey.Auto(0f, 0f));
			warped.AddKey(FloatKey.Auto(1f, 1f));
			warped.AddKey(FloatKey.Auto(2f, 3f));
			warped.AddKey(FloatKey.Auto(3f, 0f));

			CurveOps.WarpRange(warped, 1f, 2f, 10f, 14f);

			// eval(warped, mappedT) ≈ eval(original, t) for t inside (1,2).
			// Boundary keys bridge into unwarped segments, so their Auto
			// tangents re-solve against both sides — exact preservation is
			// impossible there (documented on WarpRange; a single Hermite
			// tangent cannot keep both neighbors exact at once). Measured
			// max deviation on this fixture is ~0.077 at the boundary
			// half-segments; the range center stays much tighter.
			for (int i = 1; i < 8; i++)
			{
				float t = 1f + i / 8f;
				float mapped = 10f + (t - 1f) * 4f;

				Assert.AreEqual(
					CurveEvaluator.Evaluate(curve, t),
					CurveEvaluator.Evaluate(warped, mapped),
					0.1f,
					$"t={t}");
			}

			// Interior key correspondences are exact.
			Assert.AreEqual(
				CurveEvaluator.Evaluate(curve, 1.5f),
				CurveEvaluator.Evaluate(warped, 12f),
				0.05f);

			// Keys before t0 keep their times and values; keys after t1 shift
			// by (newT1 − t1) = 12 → the tail key at 3 lands at 15 (its value
			// and stored slopes are unchanged; Auto tangents re-solve because
			// its warped neighbor moved — documented on WarpRange).
			Assert.AreEqual(0f, warped.GetKey(0).Time, TOLERANCE);
			Assert.AreEqual(0f, warped.GetKey(0).Value, TOLERANCE);
			Assert.AreEqual(15f, warped.GetKey(3).Time, TOLERANCE);
			Assert.AreEqual(0f, warped.GetKey(3).Value, TOLERANCE);
		}

		#endregion

		#region Smooth

		[Test]
		public void Smooth_StrengthOne_ConvergesToNeighborAverage()
		{
			var curve = new FloatCurveT();
			curve.AddKey(FloatKey.Auto(0f, 0f));
			curve.AddKey(FloatKey.Auto(1f, 10f));
			curve.AddKey(FloatKey.Auto(2f, 0f));

			CurveOps.Smooth(curve, new[] { 1 }, 1f);

			Assert.AreEqual(0f, curve.GetKey(1).Value, TOLERANCE);
		}

		[Test]
		public void Smooth_StrengthHalf_MovesHalfway()
		{
			var curve = new FloatCurveT();
			curve.AddKey(FloatKey.Auto(0f, 0f));
			curve.AddKey(FloatKey.Auto(1f, 10f));
			curve.AddKey(FloatKey.Auto(2f, 0f));

			CurveOps.Smooth(curve, new[] { 1 }, 0.5f);

			Assert.AreEqual(5f, curve.GetKey(1).Value, TOLERANCE);
		}

		[Test]
		public void Smooth_EndpointsAreUntouched()
		{
			var curve = new FloatCurveT();
			curve.AddKey(FloatKey.Auto(0f, 0f));
			curve.AddKey(FloatKey.Auto(1f, 10f));
			curve.AddKey(FloatKey.Auto(2f, 0f));

			CurveOps.Smooth(curve, new[] { 0, 2 }, 1f);

			Assert.AreEqual(0f, curve.GetKey(0).Value, TOLERANCE);
			Assert.AreEqual(0f, curve.GetKey(2).Value, TOLERANCE);
		}

		#endregion

		#region Reduce

		[Test]
		public void Reduce_StraightLine_RemovesAllInteriorKeys()
		{
			var curve = new FloatCurveT();

			for (int i = 0; i <= 5; i++)
			{
				curve.AddKey(new FloatKey(i, i, 0f, 0f, ETangentMode.Linear));
			}

			float removed = CurveOps.Reduce(curve, 0.001f);

			Assert.AreEqual(2, curve.KeyCount);
			Assert.AreEqual(4f / 6f, removed, 1e-6f);
		}

		[Test]
		public void Reduce_SineCurve_StaysWithinTolerance()
		{
			var curve = new FloatCurveT();

			for (int i = 0; i < 13; i++)
			{
				float t = i * 0.5f;
				curve.AddKey(FloatKey.Auto(t, MathF.Sin(t)));
			}

			const float tolerance = 0.05f;

			CurveOps.Reduce(curve, tolerance);

			Assert.Less(curve.KeyCount, 13, "Reduce should remove some keys.");

			// Dense deviation stays within the tolerance (with slack for the
			// inter-sample gap of the reference grid).
			for (int i = 0; i <= 96; i++)
			{
				float t = 6f * i / 96f;

				float expected = MathF.Sin(t);
				float actual = CurveEvaluator.Evaluate(curve, t);

				Assert.LessOrEqual(
					MathF.Abs(actual - expected),
					tolerance * 2f,
					$"t={t}");
			}
		}

		#endregion

		#region Resample

		[Test]
		public void Resample_UniformKeys_PreservesShape()
		{
			var curve = new FloatCurveT();

			for (int i = 0; i <= 8; i++)
			{
				float t = i * 0.25f;
				curve.AddKey(FloatKey.Auto(t, MathF.Sin(t)));
			}

			var reference = new FloatCurveT();

			for (int i = 0; i <= 8; i++)
			{
				float t = i * 0.25f;
				reference.AddKey(FloatKey.Auto(t, MathF.Sin(t)));
			}

			CurveOps.Resample(curve, 120f);

			Assert.AreEqual(0f, curve.StartTime, TOLERANCE);
			Assert.AreEqual(2f, curve.EndTime, TOLERANCE);
			Assert.AreEqual(241, curve.KeyCount);

			for (int i = 0; i <= 100; i++)
			{
				float t = 2f * i / 100f;

				Assert.AreEqual(
					CurveEvaluator.Evaluate(reference, t),
					CurveEvaluator.Evaluate(curve, t),
					1e-3f,
					$"t={t}");
			}
		}

		#endregion

		#region Determinism

		[Test]
		public void Determinism_SameOps_IdenticalKeyArrays()
		{
			FloatCurveT Build()
			{
				var c = new FloatCurveT();
				c.AddKey(FloatKey.Auto(0f, 0f));
				c.AddKey(FloatKey.Auto(1f, 2f));
				c.AddKey(FloatKey.Auto(2f, 1f));
				c.AddKey(FloatKey.Auto(3f, 5f));
				c.AddKey(FloatKey.Auto(4f, 0f));
				return c;
			}

			void Ops(FloatCurveT c)
			{
				CurveOps.TranslateKeys(c, new[] { 1, 3 }, 0.5f);
				CurveOps.ScaleKeysAbout(c, new[] { 1, 2 }, 1f, 1.5f, 2f);
				CurveOps.WarpRange(c, 2f, 3f, 2f, 4f);
				CurveOps.Smooth(c, new[] { 1, 2 }, 0.25f);
			}

			var a = Build();
			var b = Build();

			Ops(a);
			Ops(b);

			Assert.AreEqual(a.KeyCount, b.KeyCount);

			for (int i = 0; i < a.KeyCount; i++)
			{
				FloatKey ka = a.GetKey(i);
				FloatKey kb = b.GetKey(i);

				Assert.AreEqual(ka.Time, kb.Time, 0f, $"key{i} time");
				Assert.AreEqual(ka.Value, kb.Value, 0f, $"key{i} value");
				Assert.AreEqual(ka.InTangent, kb.InTangent, 0f, $"key{i} in");
				Assert.AreEqual(ka.OutTangent, kb.OutTangent, 0f, $"key{i} out");
				Assert.AreEqual(ka.Mode, kb.Mode, $"key{i} mode");
			}
		}

		#endregion

		#region Merge (unmasked)

		[Test]
		public void Merge_BlendsValuesByWeight()
		{
			var a = new FloatCurveT();
			a.AddKey(FloatKey.Auto(0f, 0f));
			a.AddKey(FloatKey.Auto(1f, 1f));

			var b = new FloatCurveT();
			b.AddKey(FloatKey.Auto(0f, 10f));
			b.AddKey(FloatKey.Auto(1f, 20f));
			b.AddKey(FloatKey.Auto(2f, 30f));

			FloatCurveT merged = CurveOps.Merge(a, b, 0.5f);

			Assert.AreEqual(3, merged.KeyCount);
			Assert.AreEqual(5f, merged.GetKey(0).Value, TOLERANCE);
			Assert.AreEqual(10.5f, merged.GetKey(1).Value, TOLERANCE);
			// b-only key: eval a (clamps to 1) lerped toward 30 by 0.5 → 15.5.
			Assert.AreEqual(15.5f, merged.GetKey(2).Value, TOLERANCE);
		}

		#endregion
	}
}
