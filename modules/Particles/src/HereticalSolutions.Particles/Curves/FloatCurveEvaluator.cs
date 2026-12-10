using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Pure-function evaluation of <see cref="FloatCurve"/>. Keys are assumed sorted by
	/// time (call <see cref="SortKeys"/> once after authoring). Hermite-smooth between
	/// keys; honors the curve's wrap mode outside the key range.
	/// </summary>
	public static class FloatCurveEvaluator
	{
		/// <summary>Sort keys ascending by time (idempotent). Call after authoring.</summary>
		public static void SortKeys(FloatCurve curve)
		{
			if (curve == null || curve.Keys == null)
				return;

			Array.Sort(curve.Keys, (a, b) => a.Time.CompareTo(b.Time));
		}

		/// <summary>Evaluate the curve at normalized time <paramref name="t"/>.</summary>
		public static float Evaluate(FloatCurve curve, float t)
		{
			if (curve == null || curve.Keys == null || curve.Keys.Length == 0)
				return 0f;

			var keys = curve.Keys;

			if (keys.Length == 1)
				return keys[0].Value;

			t = ApplyWrap(curve.WrapMode, t, keys[0].Time, keys[keys.Length - 1].Time);

			// Before first / after last (post-wrap clamp).
			if (t <= keys[0].Time)
				return keys[0].Value;
			if (t >= keys[keys.Length - 1].Time)
				return keys[keys.Length - 1].Value;

			// Binary search for the segment containing t.
			int lo = 0;
			int hi = keys.Length - 1;
			while (hi - lo > 1)
			{
				int mid = (lo + hi) >> 1;
				if (keys[mid].Time <= t)
					lo = mid;
				else
					hi = mid;
			}

			ref readonly var k0 = ref keys[lo];
			ref readonly var k1 = ref keys[hi];

			float dt = k1.Time - k0.Time;
			if (dt <= 1e-6f)
				return k1.Value;

			float u = (t - k0.Time) / dt;

			// Hermite interpolation using the keys' tangents (scaled by segment width).
			float m0 = k0.OutTangent * dt;
			float m1 = k1.InTangent * dt;

			float u2 = u * u;
			float u3 = u2 * u;

			float h00 = 2f * u3 - 3f * u2 + 1f;
			float h10 = u3 - 2f * u2 + u;
			float h01 = -2f * u3 + 3f * u2;
			float h11 = u3 - u2;

			return h00 * k0.Value + h10 * m0 + h01 * k1.Value + h11 * m1;
		}

		private static float ApplyWrap(CurveWrapMode mode, float t, float tMin, float tMax)
		{
			if (mode == CurveWrapMode.Loop)
			{
				float range = tMax - tMin;
				if (range > 1e-6f)
				{
					float wrapped = (t - tMin) % range;
					if (wrapped < 0f)
						wrapped += range;
					return tMin + wrapped;
				}
			}
			return t; // Clamp: return as-is; the boundary checks clamp.
		}
	}
}
