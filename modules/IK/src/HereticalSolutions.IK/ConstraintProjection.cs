using System;
using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK
{
	/// <summary>
	/// Projects joint rotations into their allowed range of motion.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Constraints are applied as a projection: a solver proposes a local
	/// rotation, the projection clamps it. All limits are measured as the
	/// deviation from the joint's rest (bind pose) local rotation, expressed
	/// in the rest-pose local frame.
	/// </para>
	/// <para>
	/// Conventions: the bone points along local +Z. Swing is the component of
	/// the deviation that moves the bone axis; twist is the component about
	/// the bone axis. Decomposition is
	/// <c>deviation = swing * twist</c>. Clamping never uses Euler angles.
	/// </para>
	/// </remarks>
	public static class ConstraintProjection
	{
		private static readonly Vector3 BoneAxis = new Vector3(0f, 0f, 1f);

		/// <summary>
		/// Clamps a proposed local rotation into the joint's allowed range,
		/// assuming the bone points along local +Z.
		/// </summary>
		/// <param name="localRotation">
		/// The proposed parent-relative rotation.
		/// </param>
		/// <param name="restLocalRotation">
		/// The joint's bind-pose parent-relative rotation.
		/// </param>
		/// <param name="constraint">The joint's motion restriction.</param>
		/// <returns>
		/// The clamped parent-relative rotation. Always finite (NaN-safe).
		/// </returns>
		public static Quaternion Clamp(
			in Quaternion localRotation,
			in Quaternion restLocalRotation,
			in IKJointConstraint constraint)
		{
			switch (constraint.Type)
			{
				case EJointConstraintType.Hinge:

					return ClampHinge(
						localRotation,
						restLocalRotation,
						constraint);

				case EJointConstraintType.BallAndSocket:

					return ClampBallAndSocket(
						localRotation,
						restLocalRotation,
						constraint);

				case EJointConstraintType.None:
				default:

					return localRotation;
			}
		}

		/// <summary>
		/// Clamps a proposed local rotation into the joint's allowed range,
		/// for a joint whose rest-pose bone direction is
		/// <paramref name="boneDirectionLocal"/> rather than +Z.
		/// </summary>
		/// <remarks>
		/// Constraints are authored in the frame where the bone points along
		/// +Z (the "constraint frame"). The deviation is conjugated into that
		/// frame, clamped, and conjugated back:
		/// <c>devC = R^-1 * dev * R</c> with
		/// <c>R = FromToRotation(+Z, boneDirectionLocal)</c>.
		/// </remarks>
		public static Quaternion Clamp(
			in Quaternion localRotation,
			in Quaternion restLocalRotation,
			in IKJointConstraint constraint,
			in Vector3 boneDirectionLocal)
		{
			if (constraint.Type == EJointConstraintType.None)
			{
				return localRotation;
			}

			Quaternion frame = GetFrameRotation(boneDirectionLocal);

			if (IsIdentity(frame))
			{
				return Clamp(localRotation, restLocalRotation, constraint);
			}

			Quaternion inverseFrame = Quaternion.Inverse(frame);

			Quaternion deviation = ComputeDeviation(
				localRotation,
				restLocalRotation);

			// Express the deviation in the constraint frame.
			Quaternion deviationInFrame = (inverseFrame * (deviation * frame));

			// Clamp as if the bone pointed along +Z (rest = identity).
			Quaternion clampedInFrame = Clamp(
				deviationInFrame,
				Quaternion.Identity,
				constraint);

			// Convert back into the rest local frame.
			Quaternion clampedDeviation = (frame * (clampedInFrame * inverseFrame));

			return (Quaternion.Normalize(restLocalRotation) * clampedDeviation);
		}

		/// <summary>
		/// The rotation mapping the local +Z axis onto
		/// <paramref name="boneDirectionLocal"/>. Constraints are authored in
		/// the frame where the bone points along +Z; this rotation takes
		/// constraint-frame vectors into the joint's rest local frame.
		/// Returns identity when the bone already points along +Z.
		/// </summary>
		public static Quaternion GetFrameRotation(in Vector3 boneDirectionLocal)
		{
			Vector3 direction = NumericsHelpers.SafeNormalize(
				boneDirectionLocal,
				BoneAxis);

			return NumericsHelpers.FromToRotation(BoneAxis, direction);
		}

		private static bool IsIdentity(in Quaternion value)
		{
			Quaternion identity = Quaternion.Identity;

			float dx = value.X - identity.X;
			float dy = value.Y - identity.Y;
			float dz = value.Z - identity.Z;
			float dw = value.W - identity.W;

			return dx * dx + dy * dy + dz * dz + dw * dw < 1e-12f;
		}

		/// <summary>
		/// Computes the deviation of a local rotation from the rest pose,
		/// expressed in the rest-pose local frame:
		/// <c>deviation = inverse(rest) * local</c>.
		/// </summary>
		public static Quaternion ComputeDeviation(
			in Quaternion localRotation,
			in Quaternion restLocalRotation)
		{
			return (Quaternion.Inverse(Quaternion.Normalize(restLocalRotation)) * Quaternion.Normalize(localRotation));
		}

		private static Quaternion ClampHinge(
			in Quaternion localRotation,
			in Quaternion restLocalRotation,
			in IKJointConstraint constraint)
		{
			Vector3 hingeAxis = constraint.Axis;

			if (hingeAxis.LengthSquared() < NumericsHelpers.EPSILON)
			{
				// Misconfigured constraint (zero axis): treat as
				// unconstrained rather than producing garbage.
				return localRotation;
			}

			hingeAxis = Vector3.Normalize(hingeAxis);

			Quaternion deviation = ComputeDeviation(
				localRotation,
				restLocalRotation);

			// A hinge removes all swing: only the twist component about the
			// hinge axis survives, clamped to the allowed range.
			Quaternion twist = IKRotationUtils.ExtractTwist(deviation, hingeAxis);

			float signedAngle = IKRotationUtils.SignedTwistAngle(twist, hingeAxis);

			float clampedAngle = NumericsHelpers.Clamp(
				signedAngle,
				NumericsHelpers.DegToRad(constraint.MinAngle),
				NumericsHelpers.DegToRad(constraint.MaxAngle));

			return (Quaternion.Normalize(restLocalRotation) * Quaternion.CreateFromAxisAngle(hingeAxis, clampedAngle));
		}

		private static Quaternion ClampBallAndSocket(
			in Quaternion localRotation,
			in Quaternion restLocalRotation,
			in IKJointConstraint constraint)
		{
			Quaternion deviation = ComputeDeviation(
				localRotation,
				restLocalRotation);

			// --- Twist (about the bone axis) ---

			Quaternion twist = IKRotationUtils.ExtractTwist(deviation, BoneAxis);

			float twistAngle = IKRotationUtils.SignedTwistAngle(twist, BoneAxis);

			float clampedTwistAngle = NumericsHelpers.Clamp(
				twistAngle,
				NumericsHelpers.DegToRad(constraint.MinTwist),
				NumericsHelpers.DegToRad(constraint.MaxTwist));

			Quaternion clampedTwist = Quaternion.CreateFromAxisAngle(
				BoneAxis,
				clampedTwistAngle);

			// --- Swing (everything but the twist) ---

			Quaternion swing = (deviation * Quaternion.Inverse(twist));

			NumericsHelpers.ToAxisAngle(swing, out Vector3 swingAxis, out float swingAngle);

			float maxSwingX = NumericsHelpers.DegToRad(MathF.Max(0f, constraint.MaxSwingX));
			float maxSwingY = NumericsHelpers.DegToRad(MathF.Max(0f, constraint.MaxSwingY));

			Quaternion clampedSwing;

			if (swingAngle < NumericsHelpers.EPSILON
				|| (maxSwingX < NumericsHelpers.EPSILON && maxSwingY < NumericsHelpers.EPSILON))
			{
				// No swing to clamp, or swing fully disallowed.
				clampedSwing = Quaternion.Identity;
			}
			else
			{
				// Elliptical cone: for a swing direction angle psi, the
				// allowed swing radius is the ellipse radius at psi.
				float cosPsi = swingAxis.X;
				float sinPsi = swingAxis.Y;

				float ellipseX = MathF.Max(maxSwingX, NumericsHelpers.EPSILON);
				float ellipseY = MathF.Max(maxSwingY, NumericsHelpers.EPSILON);

				float denominator = MathF.Sqrt(
					ellipseY * ellipseY * cosPsi * cosPsi
					+ ellipseX * ellipseX * sinPsi * sinPsi);

				float allowedAngle =
					(ellipseX * ellipseY) / MathF.Max(denominator, NumericsHelpers.EPSILON);

				float clampedSwingAngle = MathF.Min(swingAngle, allowedAngle);

				clampedSwing = Quaternion.CreateFromAxisAngle(
					swingAxis,
					clampedSwingAngle);
			}

			return (Quaternion.Normalize(restLocalRotation) * (clampedSwing * clampedTwist));
		}
	}
}
