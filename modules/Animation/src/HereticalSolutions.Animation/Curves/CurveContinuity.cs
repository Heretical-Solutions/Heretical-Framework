using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// Continuity enforcement for animation curves: quaternion hemisphere
	/// sign-unrolling and Euler angle unwrapping. Run these after authoring
	/// or editing curves, before consumption (AN-2).
	/// </summary>
	public static class CurveContinuity
	{
		/// <summary>
		/// Flips each key's quaternion sign so that
		/// <c>Quaternion.Dot(prev, cur) &gt;= 0</c> across the sorted key
		/// list (shortest-path storage). A flipped quaternion represents the
		/// same rotation, so this is value-preserving.
		/// </summary>
		public static void EnforceQuaternionNeighborhood(QuatCurve curve)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			List<QuatKey> keys = curve.MutableKeys;

			for (int i = 1; i < keys.Count; i++)
			{
				QuatKey prev = keys[i - 1];
				QuatKey cur = keys[i];

				if (Quaternion.Dot(prev.Value, cur.Value) < 0f)
				{
					Quaternion v = cur.Value;

					cur.Value = new Quaternion(-v.X, -v.Y, -v.Z, -v.W);

					keys[i] = cur;
				}
			}
		}

		/// <summary>
		/// Unwraps each of the three Euler-angle component curves so that
		/// consecutive key values differ by less than 180°, removing ±360°
		/// jumps. Component curves keep their own time grids; values are
		/// expected in degrees.
		/// </summary>
		public static void EnforceEulerUnroll(
			FloatCurveT x,
			FloatCurveT y,
			FloatCurveT z)
		{
			if (x != null)
			{
				UnrollAxis(x);
			}

			if (y != null)
			{
				UnrollAxis(y);
			}

			if (z != null)
			{
				UnrollAxis(z);
			}
		}

		/// <summary>
		/// Unwraps one axis: each key's value is shifted by ±360° steps to
		/// sit closest to the previous key's value.
		/// </summary>
		private static void UnrollAxis(FloatCurveT curve)
		{
			List<FloatKey> keys = curve.MutableKeys;

			for (int i = 1; i < keys.Count; i++)
			{
				FloatKey prev = keys[i - 1];
				FloatKey cur = keys[i];

				float delta = (cur.Value - prev.Value) % 360f;

				if (delta > 180f)
				{
					delta -= 360f;
				}
				else if (delta <= -180f)
				{
					delta += 360f;
				}

				float unrolled = prev.Value + delta;

				if (unrolled != cur.Value)
				{
					cur.Value = unrolled;

					keys[i] = cur;
				}
			}
		}
	}
}
