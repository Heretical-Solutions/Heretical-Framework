using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Pure-function evaluation of <see cref="MinMaxGradient"/>. The particle's own seed
	/// (<c>random01</c>) drives the random modes for deterministic variation.
	/// </summary>
	public static class MinMaxGradientEvaluator
	{
		/// <summary>Evaluate at normalized lifetime <paramref name="t"/>, returning RGBA.</summary>
		public static Vector4 Evaluate(in MinMaxGradient gradient, float t, float random01)
		{
			switch (gradient.Mode)
			{
				case MinMaxGradientMode.Color:
					return new Vector4(gradient.ColorMinR, gradient.ColorMinG, gradient.ColorMinB, gradient.ColorMinA);

				case MinMaxGradientMode.RandomBetweenColors:
					return new Vector4(
						Lerp(gradient.ColorMinR, gradient.ColorMaxR, random01),
						Lerp(gradient.ColorMinG, gradient.ColorMaxG, random01),
						Lerp(gradient.ColorMinB, gradient.ColorMaxB, random01),
						Lerp(gradient.ColorMinA, gradient.ColorMaxA, random01));

				case MinMaxGradientMode.Gradient:
					return GradientEvaluator.Evaluate(gradient.GradientMin, t);

				case MinMaxGradientMode.RandomBetweenGradients:
					Vector4 lo = GradientEvaluator.Evaluate(gradient.GradientMin, t);
					Vector4 hi = GradientEvaluator.Evaluate(gradient.GradientMax, t);
					return lo + (hi - lo) * random01;

				case MinMaxGradientMode.RandomColor:
					return PickRandomKey(gradient.GradientMin, random01);

				default:
					return Vector4.One;
			}
		}

		/// <summary>Evaluate at t=0 (spawn-time color).</summary>
		public static Vector4 EvaluateAtSpawn(in MinMaxGradient gradient, float random01)
		{
			return Evaluate(gradient, 0f, random01);
		}

		/// <summary>
		/// True when the value does not vary over normalized lifetime (Color /
		/// RandomBetweenColors / RandomColor). Lets updaters hoist evaluation out of the
		/// per-particle loop.
		/// </summary>
		public static bool IsConstantOverTime(in MinMaxGradient gradient)
		{
			return gradient.Mode == MinMaxGradientMode.Color
				|| gradient.Mode == MinMaxGradientMode.RandomBetweenColors
				|| gradient.Mode == MinMaxGradientMode.RandomColor;
		}

		private static Vector4 PickRandomKey(Gradient gradient, float random01)
		{
			if (gradient == null || gradient.ColorKeys == null || gradient.ColorKeys.Length == 0)
				return Vector4.One;

			var keys = gradient.ColorKeys;
			int index = (int)(random01 * keys.Length);
			if (index >= keys.Length)
				index = keys.Length - 1;

			ref readonly var k = ref keys[index];
			float alpha = 1f;
			if (gradient.AlphaKeys != null && gradient.AlphaKeys.Length > 0)
				alpha = gradient.AlphaKeys[index < gradient.AlphaKeys.Length ? index : gradient.AlphaKeys.Length - 1].Alpha;

			return new Vector4(k.R, k.G, k.B, alpha);
		}

		private static float Lerp(float a, float b, float t)
		{
			return a + (b - a) * t;
		}
	}
}
