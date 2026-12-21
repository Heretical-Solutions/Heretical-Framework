using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// Allocation-free, pure-function curve evaluation. Keys are assumed
	/// sorted by ascending time (guaranteed by the curve classes).
	/// Hermite-smooth between keys with stored tangent slopes multiplied by
	/// the segment duration (Particles evaluator precedent); honors the
	/// curve's wrap mode outside the key range.
	/// </summary>
	/// <remarks>
	/// Quaternion evaluation is <b>nlerp</b> (normalized lerp) between
	/// sign-unrolled keys, regardless of <see cref="QuatKey.Mode"/> — the
	/// mode is retained on <see cref="QuatKey"/> for future squad support.
	/// A stray sign (a key entering the opposite hemisphere, e.g. authored
	/// without <see cref="CurveContinuity.EnforceQuaternionNeighborhood"/>)
	/// is corrected on the fly so evaluation never takes the long path.
	/// </remarks>
	public static class CurveEvaluator
	{
		#region Float

		/// <summary>Evaluates the curve at absolute time <paramref name="time"/> (seconds).</summary>
		public static float Evaluate(FloatCurveT curve, float time)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			List<FloatKey> keys = curve.MutableKeys;

			int count = keys.Count;

			if (count == 0)
			{
				return 0f;
			}

			if (count == 1)
			{
				return keys[0].Value;
			}

			time = ApplyWrap(curve.Wrap, time, keys[0].Time, keys[count - 1].Time);

			// Before first / after last (post-wrap clamp).
			if (time <= keys[0].Time)
			{
				return keys[0].Value;
			}

			if (time >= keys[count - 1].Time)
			{
				return keys[count - 1].Value;
			}

			int lo = LocateSegment(keys, time);

			FloatKey k0 = keys[lo];
			FloatKey k1 = keys[lo + 1];

			float dt = k1.Time - k0.Time;

			if (dt <= NumericsHelpers.EPSILON)
			{
				return k1.Value;
			}

			float u = (time - k0.Time) / dt;

			return Hermite(
				k0.Value, k0.OutTangent * dt,
				k1.Value, k1.InTangent * dt,
				u);
		}

		/// <summary>Cubic Hermite basis evaluation.</summary>
		private static float Hermite(float v0, float m0, float v1, float m1, float u)
		{
			float u2 = u * u;
			float u3 = u2 * u;

			float h00 = 2f * u3 - 3f * u2 + 1f;
			float h10 = u3 - 2f * u2 + u;
			float h01 = -2f * u3 + 3f * u2;
			float h11 = u3 - u2;

			return h00 * v0 + h10 * m0 + h01 * v1 + h11 * m1;
		}

		/// <summary>
		/// Binary search for the segment containing <paramref name="time"/>:
		/// returns the index of the segment's start key (Particles
		/// precedent). Requires <paramref name="time"/> to be strictly
		/// inside (first, last).
		/// </summary>
		private static int LocateSegment(List<FloatKey> keys, float time)
		{
			int lo = 0;
			int hi = keys.Count - 1;

			while (hi - lo > 1)
			{
				int mid = (lo + hi) >> 1;

				if (keys[mid].Time <= time)
				{
					lo = mid;
				}
				else
				{
					hi = mid;
				}
			}

			return lo;
		}

		#endregion

		#region Vec2

		/// <summary>Evaluates the curve at absolute time <paramref name="time"/> (seconds).</summary>
		public static Vector2 Evaluate(Vec2Curve curve, float time)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			List<Vec2Key> keys = curve.MutableKeys;

			int count = keys.Count;

			if (count == 0)
			{
				return Vector2.Zero;
			}

			if (count == 1)
			{
				return keys[0].Value;
			}

			time = ApplyWrap(curve.Wrap, time, keys[0].Time, keys[count - 1].Time);

			if (time <= keys[0].Time)
			{
				return keys[0].Value;
			}

			if (time >= keys[count - 1].Time)
			{
				return keys[count - 1].Value;
			}

			int lo = LocateSegment(keys, time);

			Vec2Key k0 = keys[lo];
			Vec2Key k1 = keys[lo + 1];

			float dt = k1.Time - k0.Time;

			if (dt <= NumericsHelpers.EPSILON)
			{
				return k1.Value;
			}

			float u = (time - k0.Time) / dt;

			return Hermite(
				k0.Value, k0.OutTangent * dt,
				k1.Value, k1.InTangent * dt,
				u);
		}

		private static Vector2 Hermite(Vector2 v0, Vector2 m0, Vector2 v1, Vector2 m1, float u)
		{
			float u2 = u * u;
			float u3 = u2 * u;

			float h00 = 2f * u3 - 3f * u2 + 1f;
			float h10 = u3 - 2f * u2 + u;
			float h01 = -2f * u3 + 3f * u2;
			float h11 = u3 - u2;

			return h00 * v0 + h10 * m0 + h01 * v1 + h11 * m1;
		}

		private static int LocateSegment(List<Vec2Key> keys, float time)
		{
			int lo = 0;
			int hi = keys.Count - 1;

			while (hi - lo > 1)
			{
				int mid = (lo + hi) >> 1;

				if (keys[mid].Time <= time)
				{
					lo = mid;
				}
				else
				{
					hi = mid;
				}
			}

			return lo;
		}

		#endregion

		#region Vec3

		/// <summary>Evaluates the curve at absolute time <paramref name="time"/> (seconds).</summary>
		public static Vector3 Evaluate(Vec3Curve curve, float time)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			List<Vec3Key> keys = curve.MutableKeys;

			int count = keys.Count;

			if (count == 0)
			{
				return Vector3.Zero;
			}

			if (count == 1)
			{
				return keys[0].Value;
			}

			time = ApplyWrap(curve.Wrap, time, keys[0].Time, keys[count - 1].Time);

			if (time <= keys[0].Time)
			{
				return keys[0].Value;
			}

			if (time >= keys[count - 1].Time)
			{
				return keys[count - 1].Value;
			}

			int lo = LocateSegment(keys, time);

			Vec3Key k0 = keys[lo];
			Vec3Key k1 = keys[lo + 1];

			float dt = k1.Time - k0.Time;

			if (dt <= NumericsHelpers.EPSILON)
			{
				return k1.Value;
			}

			float u = (time - k0.Time) / dt;

			return Hermite(
				k0.Value, k0.OutTangent * dt,
				k1.Value, k1.InTangent * dt,
				u);
		}

		private static Vector3 Hermite(Vector3 v0, Vector3 m0, Vector3 v1, Vector3 m1, float u)
		{
			float u2 = u * u;
			float u3 = u2 * u;

			float h00 = 2f * u3 - 3f * u2 + 1f;
			float h10 = u3 - 2f * u2 + u;
			float h01 = -2f * u3 + 3f * u2;
			float h11 = u3 - u2;

			return h00 * v0 + h10 * m0 + h01 * v1 + h11 * m1;
		}

		private static int LocateSegment(List<Vec3Key> keys, float time)
		{
			int lo = 0;
			int hi = keys.Count - 1;

			while (hi - lo > 1)
			{
				int mid = (lo + hi) >> 1;

				if (keys[mid].Time <= time)
				{
					lo = mid;
				}
				else
				{
					hi = mid;
				}
			}

			return lo;
		}

		#endregion

		#region Vec4

		/// <summary>Evaluates the curve at absolute time <paramref name="time"/> (seconds).</summary>
		public static Vector4 Evaluate(Vec4Curve curve, float time)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			List<Vec4Key> keys = curve.MutableKeys;

			int count = keys.Count;

			if (count == 0)
			{
				return Vector4.Zero;
			}

			if (count == 1)
			{
				return keys[0].Value;
			}

			time = ApplyWrap(curve.Wrap, time, keys[0].Time, keys[count - 1].Time);

			if (time <= keys[0].Time)
			{
				return keys[0].Value;
			}

			if (time >= keys[count - 1].Time)
			{
				return keys[count - 1].Value;
			}

			int lo = LocateSegment(keys, time);

			Vec4Key k0 = keys[lo];
			Vec4Key k1 = keys[lo + 1];

			float dt = k1.Time - k0.Time;

			if (dt <= NumericsHelpers.EPSILON)
			{
				return k1.Value;
			}

			float u = (time - k0.Time) / dt;

			return Hermite(
				k0.Value, k0.OutTangent * dt,
				k1.Value, k1.InTangent * dt,
				u);
		}

		private static Vector4 Hermite(Vector4 v0, Vector4 m0, Vector4 v1, Vector4 m1, float u)
		{
			float u2 = u * u;
			float u3 = u2 * u;

			float h00 = 2f * u3 - 3f * u2 + 1f;
			float h10 = u3 - 2f * u2 + u;
			float h01 = -2f * u3 + 3f * u2;
			float h11 = u3 - u2;

			return h00 * v0 + h10 * m0 + h01 * v1 + h11 * m1;
		}

		private static int LocateSegment(List<Vec4Key> keys, float time)
		{
			int lo = 0;
			int hi = keys.Count - 1;

			while (hi - lo > 1)
			{
				int mid = (lo + hi) >> 1;

				if (keys[mid].Time <= time)
				{
					lo = mid;
				}
				else
				{
					hi = mid;
				}
			}

			return lo;
		}

		#endregion

		#region Quaternion

		/// <summary>
		/// Evaluates the rotation curve at absolute time
		/// <paramref name="time"/> (seconds) via nlerp between the
		/// surrounding keys. Adjacent signs are corrected on the fly so a
		/// stray opposite-hemisphere key cannot cause a long-path spin.
		/// </summary>
		public static Quaternion Evaluate(QuatCurve curve, float time)
		{
			if (curve == null)
			{
				throw new ArgumentNullException(nameof(curve));
			}

			List<QuatKey> keys = curve.MutableKeys;

			int count = keys.Count;

			if (count == 0)
			{
				return Quaternion.Identity;
			}

			if (count == 1)
			{
				return keys[0].Value;
			}

			time = ApplyWrap(curve.Wrap, time, keys[0].Time, keys[count - 1].Time);

			if (time <= keys[0].Time)
			{
				return keys[0].Value;
			}

			if (time >= keys[count - 1].Time)
			{
				return keys[count - 1].Value;
			}

			int lo = LocateSegment(keys, time);

			QuatKey k0 = keys[lo];
			QuatKey k1 = keys[lo + 1];

			float dt = k1.Time - k0.Time;

			if (dt <= NumericsHelpers.EPSILON)
			{
				return k1.Value;
			}

			float u = (time - k0.Time) / dt;

			return Nlerp(k0.Value, k1.Value, u);
		}

		/// <summary>
		/// Shortest-path normalized lerp: negates <paramref name="b"/> when
		/// it sits in the opposite hemisphere of <paramref name="a"/>, then
		/// lerps and normalizes. Falls back to <paramref name="a"/> when the
		/// blend degenerates (opposing keys cancel out).
		/// </summary>
		private static Quaternion Nlerp(Quaternion a, Quaternion b, float u)
		{
			if (Quaternion.Dot(a, b) < 0f)
			{
				b = new Quaternion(-b.X, -b.Y, -b.Z, -b.W);
			}

			Quaternion result = a + (b - a) * u;

			float lengthSq = result.LengthSquared();

			if (lengthSq < NumericsHelpers.EPSILON)
			{
				return a;
			}

			return Quaternion.Normalize(result);
		}

		private static int LocateSegment(List<QuatKey> keys, float time)
		{
			int lo = 0;
			int hi = keys.Count - 1;

			while (hi - lo > 1)
			{
				int mid = (lo + hi) >> 1;

				if (keys[mid].Time <= time)
				{
					lo = mid;
				}
				else
				{
					hi = mid;
				}
			}

			return lo;
		}

		#endregion

		/// <summary>
		/// Wrap handling: <see cref="ECurveWrap.Loop"/> repeats the keyed
		/// range; <see cref="ECurveWrap.Clamp"/> returns the time as-is (the
		/// boundary checks above perform the clamp). Particles precedent.
		/// </summary>
		private static float ApplyWrap(ECurveWrap wrap, float time, float tMin, float tMax)
		{
			if (wrap == ECurveWrap.Loop)
			{
				float range = tMax - tMin;

				if (range > NumericsHelpers.EPSILON)
				{
					float wrapped = (time - tMin) % range;

					if (wrapped < 0f)
					{
						wrapped += range;
					}

					return tMin + wrapped;
				}
			}

			return time;
		}
	}
}
