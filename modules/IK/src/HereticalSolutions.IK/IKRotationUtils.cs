using System;
using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.IK
{
	/// <summary>
	/// IK-specific rotation helpers (twist/swing decomposition). The general
	/// math helpers live in
	/// <see cref="HereticalSolutions.Math.NumericsHelpers"/>.
	/// </summary>
	public static class IKRotationUtils
	{
		/// <summary>
		/// Extracts the twist component of a rotation about a unit axis,
		/// such that <c>value = swing * twist</c>. The axis must be
		/// normalized.
		/// </summary>
		public static Quaternion ExtractTwist(Quaternion value, Vector3 unitAxis)
		{
			Vector3 vectorPart = new Vector3(value.X, value.Y, value.Z);

			float projection = Vector3.Dot(vectorPart, unitAxis);

			Vector3 twistVector = unitAxis * projection;

			var twist = new Quaternion(
				twistVector.X,
				twistVector.Y,
				twistVector.Z,
				value.W);

			if (MathF.Abs(twist.LengthSquared()) < 1e-12f)
			{
				// Degenerate case (180 degree rotation about an axis
				// perpendicular to unitAxis): no measurable twist.
				return Quaternion.Identity;
			}

			return Quaternion.Normalize(twist);
		}

		/// <summary>
		/// The signed angle of a twist quaternion about its unit axis,
		/// in radians, in the range (-π, π].
		/// </summary>
		public static float SignedTwistAngle(Quaternion twist, Vector3 unitAxis)
		{
			Vector3 vectorPart = new Vector3(twist.X, twist.Y, twist.Z);

			float sinHalf = Vector3.Dot(vectorPart, unitAxis);

			return 2f * MathF.Atan2(sinHalf, twist.W);
		}

		/// <summary>
		/// The unsigned angle of a rotation in radians, in [0, π].
		/// </summary>
		public static float RotationAngle(Quaternion value)
		{
			NumericsHelpers.ToAxisAngle(value, out _, out float angle);

			return angle;
		}
	}
}
