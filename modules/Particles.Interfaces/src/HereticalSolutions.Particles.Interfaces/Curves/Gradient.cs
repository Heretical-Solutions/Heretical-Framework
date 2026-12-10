using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A color key in a <see cref="Gradient"/> (position + RGBA color).
	/// </summary>
	[Serializable]
	public struct GradientColorKey
	{
		public float Time;
		public float R;
		public float G;
		public float B;

		public GradientColorKey(float time, float r, float g, float b)
		{
			Time = time;
			R = r;
			G = g;
			B = b;
		}
	}

	/// <summary>
	/// An alpha key in a <see cref="Gradient"/> (position + alpha).
	/// </summary>
	[Serializable]
	public struct GradientAlphaKey
	{
		public float Time;
		public float Alpha;

		public GradientAlphaKey(float time, float alpha)
		{
			Time = time;
			Alpha = alpha;
		}
	}

	/// <summary>
	/// Engine-agnostic RGBA gradient over normalized time [0..1].
	/// Color and alpha keys are independent tracks, linearly interpolated.
	/// </summary>
	[Serializable]
	public sealed class Gradient
	{
		public GradientColorKey[] ColorKeys = new GradientColorKey[0];

		public GradientAlphaKey[] AlphaKeys = new GradientAlphaKey[0];

		/// <summary>A constant single-color gradient.</summary>
		public static Gradient Constant(float r, float g, float b, float a)
		{
			return new Gradient
			{
				ColorKeys = new[]
				{
					new GradientColorKey(0f, r, g, b),
					new GradientColorKey(1f, r, g, b),
				},
				AlphaKeys = new[]
				{
					new GradientAlphaKey(0f, a),
					new GradientAlphaKey(1f, a),
				},
			};
		}

		/// <summary>Opaque white over the whole range.</summary>
		public static Gradient White()
		{
			return Constant(1f, 1f, 1f, 1f);
		}
	}
}
