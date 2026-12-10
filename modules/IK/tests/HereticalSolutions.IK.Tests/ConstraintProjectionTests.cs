using NUnit.Framework;

using System;

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK.Tests
{
	[TestFixture]
	public class ConstraintProjectionTests
	{
		private const float ANGLE_TOLERANCE_DEG = 0.5f;

		private static readonly Vector3 BoneAxis = new Vector3(0f, 0f, 1f);

		// ---------------------------------------------------------------
		// Helpers
		// ---------------------------------------------------------------

		private static float TwistAngleDeg(
			Quaternion rest,
			Quaternion local,
			Vector3 axis)
		{
			Quaternion deviation = ConstraintProjection.ComputeDeviation(
				local,
				rest);

			Quaternion twist = IKRotationUtils.ExtractTwist(
				deviation,
				Vector3.Normalize(axis));

			return NumericsHelpers.RadToDeg(
				IKRotationUtils.SignedTwistAngle(twist, Vector3.Normalize(axis)));
		}

		private static float SwingAngleDeg(Quaternion rest, Quaternion local)
		{
			Quaternion deviation = ConstraintProjection.ComputeDeviation(
				local,
				rest);

			Quaternion twist = IKRotationUtils.ExtractTwist(deviation, BoneAxis);

			Quaternion swing = (deviation * Quaternion.Inverse(twist));

			return NumericsHelpers.RadToDeg(IKRotationUtils.RotationAngle(swing));
		}

		private static Vector3 BoneDirectionInRestFrame(
			Quaternion rest,
			Quaternion local)
		{
			Quaternion deviation = ConstraintProjection.ComputeDeviation(
				local,
				rest);

			return Vector3.Transform(BoneAxis, deviation);
		}

		private static float EllipseRadiusDeg(
			float maxSwingXDeg,
			float maxSwingYDeg,
			Vector3 swingAxis)
		{
			// Matches the documented elliptical-cone clamp:
			// r(psi) = (ex*ey) / sqrt(ey^2 cos^2 psi + ex^2 sin^2 psi)
			// where psi is the swing axis direction angle in the XY plane.
			float ex = NumericsHelpers.DegToRad(maxSwingXDeg);
			float ey = NumericsHelpers.DegToRad(maxSwingYDeg);

			float cosPsi = swingAxis.X;
			float sinPsi = swingAxis.Y;

			float denominator = MathF.Sqrt(
				ey * ey * cosPsi * cosPsi + ex * ex * sinPsi * sinPsi);

			return NumericsHelpers.RadToDeg((ex * ey) / denominator);
		}

		private static void AssertFinite(Quaternion value, string message)
		{
			Assert.IsFalse(
				NumericsHelpers.AnyNaN(value),
				$"{message}: Quaternion has NaN components ({value})");
		}

		// ---------------------------------------------------------------
		// Hinge
		// ---------------------------------------------------------------

		[Test]
		public void Hinge_WithinLimits_PassesThrough()
		{
			var constraint = IKJointConstraint.Hinge(BoneAxis, -45f, 45f);

			Quaternion rest = Quaternion.Identity;
			Quaternion local = Quaternion.CreateFromAxisAngle(BoneAxis, NumericsHelpers.DegToRad(30f));

			Quaternion clamped = ConstraintProjection.Clamp(local, rest, constraint);

			AssertFinite(clamped, "clamped");

			float angleError = NumericsHelpers.RadToDeg(
				IKRotationUtils.RotationAngle(
					(Quaternion.Inverse(local) * clamped)));

			Assert.Less(
				angleError,
				ANGLE_TOLERANCE_DEG,
				"rotation within limits must pass through unchanged");
		}

		[Test]
		public void Hinge_ExceedsMax_ClampedToMax()
		{
			var constraint = IKJointConstraint.Hinge(BoneAxis, -45f, 45f);

			Quaternion rest = Quaternion.Identity;
			Quaternion local = Quaternion.CreateFromAxisAngle(BoneAxis, NumericsHelpers.DegToRad(90f));

			Quaternion clamped = ConstraintProjection.Clamp(local, rest, constraint);

			Assert.AreEqual(
				45f,
				TwistAngleDeg(rest, clamped, BoneAxis),
				ANGLE_TOLERANCE_DEG);
		}

		[Test]
		public void Hinge_ExceedsMin_ClampedToMin()
		{
			var constraint = IKJointConstraint.Hinge(BoneAxis, -45f, 45f);

			Quaternion rest = Quaternion.Identity;
			Quaternion local = Quaternion.CreateFromAxisAngle(BoneAxis, NumericsHelpers.DegToRad(-90f));

			Quaternion clamped = ConstraintProjection.Clamp(local, rest, constraint);

			Assert.AreEqual(
				-45f,
				TwistAngleDeg(rest, clamped, BoneAxis),
				ANGLE_TOLERANCE_DEG);
		}

		[Test]
		public void Hinge_RemovesSwing()
		{
			var constraint = IKJointConstraint.Hinge(BoneAxis, -180f, 180f);

			Quaternion rest = Quaternion.Identity;

			// Pure swing: rotation about X, nothing about the hinge axis Z.
			Quaternion local = Quaternion.CreateFromAxisAngle(
				new Vector3(1f, 0f, 0f),
				NumericsHelpers.DegToRad(60f));

			Quaternion clamped = ConstraintProjection.Clamp(local, rest, constraint);

			// The bone must stay in the hinge plane (perpendicular to the
			// hinge axis component preserved).
			Vector3 boneDir = BoneDirectionInRestFrame(rest, clamped);

			Assert.AreEqual(
				BoneAxis.Z,
				Vector3.Dot(boneDir, BoneAxis),
				1e-3f,
				"hinge must preserve the bone's component along the hinge axis");

			Assert.AreEqual(
				0f,
				SwingAngleDeg(rest, clamped),
				ANGLE_TOLERANCE_DEG,
				"hinge must remove all swing");
		}

		[Test]
		public void Hinge_AboutNonBoneAxis()
		{
			Vector3 axisX = new Vector3(1f, 0f, 0f);

			var constraint = IKJointConstraint.Hinge(axisX, -30f, 30f);

			Quaternion rest = Quaternion.Identity;
			Quaternion local = Quaternion.CreateFromAxisAngle(axisX, NumericsHelpers.DegToRad(60f));

			Quaternion clamped = ConstraintProjection.Clamp(local, rest, constraint);

			Assert.AreEqual(
				30f,
				TwistAngleDeg(rest, clamped, axisX),
				ANGLE_TOLERANCE_DEG);
		}

		[Test]
		public void Hinge_WithRotatedRestPose_MeasuresDeviationFromRest()
		{
			var constraint = IKJointConstraint.Hinge(BoneAxis, -45f, 45f);

			Quaternion rest = Quaternion.CreateFromAxisAngle(
				new Vector3(0f, 1f, 0f),
				NumericsHelpers.DegToRad(90f));

			// 80 degrees of twist beyond the rest pose, applied AFTER the rest
			// rotation so the twist is about the bone axis in the rest frame.
			// (The original test applied twist * rest, which puts the twist in
			// the wrong frame — the deviation frame's twist axis becomes
			// rest^-1 * boneAxis, not boneAxis.)
			Quaternion local = rest * Quaternion.CreateFromAxisAngle(BoneAxis, NumericsHelpers.DegToRad(80f));

			Quaternion clamped = ConstraintProjection.Clamp(local, rest, constraint);

			Assert.AreEqual(
				45f,
				TwistAngleDeg(rest, clamped, BoneAxis),
				ANGLE_TOLERANCE_DEG,
				"limits must be relative to the rest pose, not world space");
		}

		[Test]
		public void Hinge_ZeroAxis_TreatedAsUnconstrained()
		{
			var constraint = IKJointConstraint.Hinge(Vector3.Zero, -45f, 45f);

			Quaternion rest = Quaternion.Identity;
			Quaternion local = Quaternion.CreateFromAxisAngle(BoneAxis, NumericsHelpers.DegToRad(90f));

			Quaternion clamped = ConstraintProjection.Clamp(local, rest, constraint);

			AssertFinite(clamped, "clamped");

			float angleError = NumericsHelpers.RadToDeg(
				IKRotationUtils.RotationAngle(
					(Quaternion.Inverse(local) * clamped)));

			Assert.Less(angleError, ANGLE_TOLERANCE_DEG);
		}

		// ---------------------------------------------------------------
		// Ball and socket
		// ---------------------------------------------------------------

		[Test]
		public void BallSocket_WithinCone_PassesThrough()
		{
			var constraint = IKJointConstraint.BallAndSocket(30f, 30f, -90f, 90f);

			Quaternion rest = Quaternion.Identity;
			Quaternion local = Quaternion.CreateFromAxisAngle(
				new Vector3(1f, 0f, 0f),
				NumericsHelpers.DegToRad(20f));

			Quaternion clamped = ConstraintProjection.Clamp(local, rest, constraint);

			float angleError = NumericsHelpers.RadToDeg(
				IKRotationUtils.RotationAngle(
					(Quaternion.Inverse(local) * clamped)));

			Assert.Less(angleError, ANGLE_TOLERANCE_DEG);
		}

		[Test]
		public void BallSocket_SwingBeyondCone_ClampedToEllipse()
		{
			var constraint = IKJointConstraint.BallAndSocket(30f, 30f, -180f, 180f);

			Quaternion rest = Quaternion.Identity;
			Quaternion local = Quaternion.CreateFromAxisAngle(
				new Vector3(1f, 0f, 0f),
				NumericsHelpers.DegToRad(60f));

			Quaternion clamped = ConstraintProjection.Clamp(local, rest, constraint);

			Assert.AreEqual(
				30f,
				SwingAngleDeg(rest, clamped),
				ANGLE_TOLERANCE_DEG);
		}

		[Test]
		public void BallSocket_EllipticalCone_RespectsAnisotropicLimits()
		{
			// Swing about X tips the bone toward -Y (limited to 30 deg);
			// swing about Y tips the bone toward +X (limited to 60 deg).
			var constraint = IKJointConstraint.BallAndSocket(30f, 60f, -180f, 180f);

			Quaternion rest = Quaternion.Identity;

			// 80 degrees about X -> clamped to 30.
			Quaternion clampedX = ConstraintProjection.Clamp(
				Quaternion.CreateFromAxisAngle(new Vector3(1f, 0f, 0f), NumericsHelpers.DegToRad(80f)),
				rest,
				constraint);

			Assert.AreEqual(
				30f,
				SwingAngleDeg(rest, clampedX),
				ANGLE_TOLERANCE_DEG,
				"swing about X");

			// 80 degrees about Y -> clamped to 60.
			Quaternion clampedY = ConstraintProjection.Clamp(
				Quaternion.CreateFromAxisAngle(new Vector3(0f, 1f, 0f), NumericsHelpers.DegToRad(80f)),
				rest,
				constraint);

			Assert.AreEqual(
				60f,
				SwingAngleDeg(rest, clampedY),
				ANGLE_TOLERANCE_DEG,
				"swing about Y");

			// 80 degrees about the (1,1,0) diagonal -> clamped to the
			// ellipse radius at 45 degrees.
			Vector3 diagonal = Vector3.Normalize(new Vector3(1f, 1f, 0f));

			Quaternion clampedDiagonal = ConstraintProjection.Clamp(
				Quaternion.CreateFromAxisAngle(diagonal, NumericsHelpers.DegToRad(80f)),
				rest,
				constraint);

			Assert.AreEqual(
				EllipseRadiusDeg(30f, 60f, diagonal),
				SwingAngleDeg(rest, clampedDiagonal),
				ANGLE_TOLERANCE_DEG,
				"swing about the diagonal");
		}

		[Test]
		public void BallSocket_TwistBeyondLimit_Clamped()
		{
			var constraint = IKJointConstraint.BallAndSocket(180f, 180f, -30f, 30f);

			Quaternion rest = Quaternion.Identity;
			Quaternion local = Quaternion.CreateFromAxisAngle(BoneAxis, NumericsHelpers.DegToRad(70f));

			Quaternion clamped = ConstraintProjection.Clamp(local, rest, constraint);

			Assert.AreEqual(
				30f,
				TwistAngleDeg(rest, clamped, BoneAxis),
				ANGLE_TOLERANCE_DEG);

			Assert.AreEqual(
				0f,
				SwingAngleDeg(rest, clamped),
				ANGLE_TOLERANCE_DEG,
				"pure twist input must produce no swing");
		}

		[Test]
		public void BallSocket_SwingAndTwist_ClampedIndependently()
		{
			var constraint = IKJointConstraint.BallAndSocket(25f, 25f, -20f, 20f);

			Quaternion rest = Quaternion.Identity;

			Quaternion local = Quaternion.CreateFromAxisAngle(BoneAxis, NumericsHelpers.DegToRad(70f)) * Quaternion.CreateFromAxisAngle(new Vector3(1f, 0f, 0f), NumericsHelpers.DegToRad(50f));

			Quaternion clamped = ConstraintProjection.Clamp(local, rest, constraint);

			Assert.LessOrEqual(
				SwingAngleDeg(rest, clamped),
				25f + ANGLE_TOLERANCE_DEG,
				"swing must respect the cone");

			float twistDeg = TwistAngleDeg(rest, clamped, BoneAxis);

			Assert.GreaterOrEqual(twistDeg, -20f - ANGLE_TOLERANCE_DEG);
			Assert.LessOrEqual(twistDeg, 20f + ANGLE_TOLERANCE_DEG);
		}

		[Test]
		public void None_PassesThrough()
		{
			var constraint = IKJointConstraint.Free;

			Quaternion rest = Quaternion.Identity;
			Quaternion local = Quaternion.CreateFromAxisAngle(
				Vector3.Normalize(new Vector3(1f, 2f, 3f)),
				NumericsHelpers.DegToRad(123f));

			Quaternion clamped = ConstraintProjection.Clamp(local, rest, constraint);

			float angleError = NumericsHelpers.RadToDeg(
				IKRotationUtils.RotationAngle(
					(Quaternion.Inverse(local) * clamped)));

			Assert.Less(angleError, 1e-3f);
		}

		// ---------------------------------------------------------------
		// Fuzz
		// ---------------------------------------------------------------

		[Test]
		public void Fuzz_Hinge_NeverViolatesLimits()
		{
			var random = new System.Random(12345);

			for (int iteration = 0; iteration < 1000; iteration++)
			{
				Vector3 hingeAxis = RandomUnitVector(random);

				float minAngle = (float)(random.NextDouble() * 360.0 - 180.0);
				float maxAngle = (float)(random.NextDouble() * 360.0 - 180.0);

				if (minAngle > maxAngle)
				{
					(minAngle, maxAngle) = (maxAngle, minAngle);
				}

				var constraint = IKJointConstraint.Hinge(
					hingeAxis,
					minAngle,
					maxAngle);

				Quaternion rest = RandomRotation(random);
				Quaternion local = RandomRotation(random);

				Quaternion clamped = ConstraintProjection.Clamp(
					local,
					rest,
					constraint);

				AssertFinite(clamped, $"iteration {iteration}");

				// Twist within limits.
				float twistDeg = TwistAngleDeg(rest, clamped, hingeAxis);

				Assert.GreaterOrEqual(
					twistDeg,
					minAngle - ANGLE_TOLERANCE_DEG,
					$"iteration {iteration}: twist below min");
				Assert.LessOrEqual(
					twistDeg,
					maxAngle + ANGLE_TOLERANCE_DEG,
					$"iteration {iteration}: twist above max");

				// No swing: the bone's component along the hinge axis is
				// preserved.
				Vector3 boneDir = BoneDirectionInRestFrame(rest, clamped);

				Assert.AreEqual(
					Vector3.Dot(BoneAxis, Vector3.Normalize(hingeAxis)),
					Vector3.Dot(boneDir, Vector3.Normalize(hingeAxis)),
					1e-2f,
					$"iteration {iteration}: hinge leaked swing");
			}
		}

		[Test]
		public void Fuzz_BallSocket_NeverViolatesLimits()
		{
			var random = new System.Random(67890);

			for (int iteration = 0; iteration < 1000; iteration++)
			{
				float maxSwingX = (float)(random.NextDouble() * 170.0 + 5.0);
				float maxSwingY = (float)(random.NextDouble() * 170.0 + 5.0);

				float minTwist = (float)(random.NextDouble() * 360.0 - 180.0);
				float maxTwist = (float)(random.NextDouble() * 360.0 - 180.0);

				if (minTwist > maxTwist)
				{
					(minTwist, maxTwist) = (maxTwist, minTwist);
				}

				var constraint = IKJointConstraint.BallAndSocket(
					maxSwingX,
					maxSwingY,
					minTwist,
					maxTwist);

				Quaternion rest = RandomRotation(random);
				Quaternion local = RandomRotation(random);

				Quaternion clamped = ConstraintProjection.Clamp(
					local,
					rest,
					constraint);

				AssertFinite(clamped, $"iteration {iteration}");

				// Twist within limits.
				float twistDeg = TwistAngleDeg(rest, clamped, BoneAxis);

				Assert.GreaterOrEqual(
					twistDeg,
					minTwist - ANGLE_TOLERANCE_DEG,
					$"iteration {iteration}: twist below min");
				Assert.LessOrEqual(
					twistDeg,
					maxTwist + ANGLE_TOLERANCE_DEG,
					$"iteration {iteration}: twist above max");

				// Swing within the elliptical cone.
				Quaternion deviation = ConstraintProjection.ComputeDeviation(
					clamped,
					rest);

				Quaternion twist = IKRotationUtils.ExtractTwist(deviation, BoneAxis);
				Quaternion swing = (deviation * Quaternion.Inverse(twist));

				NumericsHelpers.ToAxisAngle(
					swing,
					out Vector3 swingAxis,
					out float swingAngleRad);

				float swingDeg = NumericsHelpers.RadToDeg(swingAngleRad);

				if (swingDeg > ANGLE_TOLERANCE_DEG)
				{
					float allowedDeg = EllipseRadiusDeg(
						maxSwingX,
						maxSwingY,
						swingAxis);

					Assert.LessOrEqual(
						swingDeg,
						allowedDeg + ANGLE_TOLERANCE_DEG,
						$"iteration {iteration}: swing outside cone " +
						$"(axis {swingAxis}, angle {swingDeg}, " +
						$"allowed {allowedDeg})");
				}
			}
		}

		private static Vector3 RandomUnitVector(System.Random random)
		{
			while (true)
			{
				var v = new Vector3(
					(float)(random.NextDouble() * 2.0 - 1.0),
					(float)(random.NextDouble() * 2.0 - 1.0),
					(float)(random.NextDouble() * 2.0 - 1.0));

				if (v.LengthSquared() > 1e-3f)
				{
					return Vector3.Normalize(v);
				}
			}
		}

		private static Quaternion RandomRotation(System.Random random)
		{
			return Quaternion.CreateFromAxisAngle(
				RandomUnitVector(random),
				(float)(random.NextDouble() * 2.0 * MathF.PI - MathF.PI));
		}
	}
}
