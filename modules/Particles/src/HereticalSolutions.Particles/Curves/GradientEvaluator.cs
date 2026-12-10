using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Pure-function evaluation of <see cref="Gradient"/>: independent linear tracks for
	/// color and alpha keys. Keys assumed sorted by time (call <see cref="SortKeys"/>).
	/// </summary>
	public static class GradientEvaluator
	{
		/// <summary>Sort both key tracks ascending by time (idempotent).</summary>
		public static void SortKeys(Gradient gradient)
		{
			if (gradient == null)
				return;

			if (gradient.ColorKeys != null)
				System.Array.Sort(gradient.ColorKeys, (a, b) => a.Time.CompareTo(b.Time));
			if (gradient.AlphaKeys != null)
				System.Array.Sort(gradient.AlphaKeys, (a, b) => a.Time.CompareTo(b.Time));
		}

		/// <summary>Evaluate the gradient at normalized time <paramref name="t"/>, returning RGBA.</summary>
		public static Vector4 Evaluate(Gradient gradient, float t)
		{
			if (gradient == null)
				return Vector4.One;

			Vector3 rgb = EvaluateColor(gradient.ColorKeys, t);
			float a = EvaluateAlpha(gradient.AlphaKeys, t);
			return new Vector4(rgb, a);
		}

		private static Vector3 EvaluateColor(GradientColorKey[] keys, float t)
		{
			if (keys == null || keys.Length == 0)
				return Vector3.One;

			if (keys.Length == 1)
				return new Vector3(keys[0].R, keys[0].G, keys[0].B);

			if (t <= keys[0].Time)
				return new Vector3(keys[0].R, keys[0].G, keys[0].B);
			if (t >= keys[keys.Length - 1].Time)
				return new Vector3(keys[keys.Length - 1].R, keys[keys.Length - 1].G, keys[keys.Length - 1].B);

			int lo = 0;
			int hi = keys.Length - 1;
			while (hi - lo > 1)
			{
				int mid = (lo + hi) >> 1;
				if (keys[mid].Time <= t) lo = mid; else hi = mid;
			}

			ref readonly var k0 = ref keys[lo];
			ref readonly var k1 = ref keys[hi];
			float dt = k1.Time - k0.Time;
			float u = dt <= 1e-6f ? 1f : (t - k0.Time) / dt;

			return new Vector3(
				k0.R + (k1.R - k0.R) * u,
				k0.G + (k1.G - k0.G) * u,
				k0.B + (k1.B - k0.B) * u);
		}

		private static float EvaluateAlpha(GradientAlphaKey[] keys, float t)
		{
			if (keys == null || keys.Length == 0)
				return 1f;

			if (keys.Length == 1)
				return keys[0].Alpha;

			if (t <= keys[0].Time)
				return keys[0].Alpha;
			if (t >= keys[keys.Length - 1].Time)
				return keys[keys.Length - 1].Alpha;

			int lo = 0;
			int hi = keys.Length - 1;
			while (hi - lo > 1)
			{
				int mid = (lo + hi) >> 1;
				if (keys[mid].Time <= t) lo = mid; else hi = mid;
			}

			ref readonly var k0 = ref keys[lo];
			ref readonly var k1 = ref keys[hi];
			float dt = k1.Time - k0.Time;
			float u = dt <= 1e-6f ? 1f : (t - k0.Time) / dt;

			return k0.Alpha + (k1.Alpha - k0.Alpha) * u;
		}
	}
}
