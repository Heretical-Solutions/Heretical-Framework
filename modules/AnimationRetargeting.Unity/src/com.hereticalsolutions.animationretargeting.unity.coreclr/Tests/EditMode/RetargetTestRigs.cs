// Re-hosted fixture helper for the AnimationRetargeting.Unity UPM
// adapter's EditMode test assembly: the two RetargetTestRigs members the
// UnityLayer fixtures consume (RotX + AngleBetween), byte-identical to the
// engine-free core test suite's helper at source pin
// e095e8099479b0028f83e968934f43380af4cd0d. The full helper ships with the
// engine-free HereticalSolutions.AnimationRetargeting.Tests suite, which is
// not a UPM assembly; only this subset is needed here.

using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.AnimationRetargeting.Tests.Retargeting
{
	/// <summary>
	/// Rotation helpers for the UnityLayer fixtures (a subset of the
	/// engine-free test suite's <c>RetargetTestRigs</c>, re-hosted for the
	/// UPM EditMode assembly).
	/// </summary>
	public static class RetargetTestRigs
	{
		/// <summary>Rotation about +X by <paramref name="degrees"/>.</summary>
		public static Quaternion RotX(float degrees)
		{
			return Quaternion.CreateFromAxisAngle(
				Vector3.UnitX,
				NumericsHelpers.DegToRad(degrees));
		}

		/// <summary>
		/// Sign-agnostic rotation angle between two quaternions:
		/// 2·atan2(|q_vec|, |q_w|) of the hemisphere-aligned delta. Stable
		/// near identity — the naive 2·acos(|dot|) sqrt-amplifies float
		/// noise near dot≈1. NOTE: the often-cited chord form
		/// 2·atan2(|a−b|, |a+b|) is the S³ geodesic — HALF the rotation
		/// angle (quats are half-angle encoded); do not use it here.
		/// </summary>
		public static float AngleBetween(Quaternion a, Quaternion b)
		{
			a = Quaternion.Normalize(a);
			b = Quaternion.Normalize(b);

			// Delta rotation: d = a * b⁻¹.
			Quaternion d = Quaternion.Normalize(
				a * Quaternion.Inverse(b));

			// Hemisphere alignment (q and −q are the same rotation).
			float w = d.W < 0f ? -d.W : d.W;

			float vecMag = System.MathF.Sqrt(
				d.X * d.X + d.Y * d.Y + d.Z * d.Z);

			return 2f * System.MathF.Atan2(vecMag, w);
		}
	}
}