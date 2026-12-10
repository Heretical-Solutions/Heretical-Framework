using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A color parameter that can be a constant color, a random color, a gradient
	/// over normalized lifetime, or two gradients bounding a random range
	/// (Unity's MinMaxGradient analog). Pure data; evaluation lives in the core.
	/// </summary>
	[Serializable]
	public struct MinMaxGradient
	{
		public MinMaxGradientMode Mode;

		/// <summary>Color for Color mode; lower bound for RandomBetweenColors.</summary>
		public float ColorMinR;
		public float ColorMinG;
		public float ColorMinB;
		public float ColorMinA;

		/// <summary>Upper bound color for RandomBetweenColors.</summary>
		public float ColorMaxR;
		public float ColorMaxG;
		public float ColorMaxB;
		public float ColorMaxA;

		/// <summary>Gradient for Gradient/RandomColor mode; lower bound for RandomBetweenGradients.</summary>
		public Gradient GradientMin;

		/// <summary>Upper-bound gradient for RandomBetweenGradients.</summary>
		public Gradient GradientMax;

		/// <summary>A constant color.</summary>
		public static MinMaxGradient FromColor(float r, float g, float b, float a)
		{
			return new MinMaxGradient
			{
				Mode = MinMaxGradientMode.Color,
				ColorMinR = r, ColorMinG = g, ColorMinB = b, ColorMinA = a,
				ColorMaxR = r, ColorMaxG = g, ColorMaxB = b, ColorMaxA = a,
			};
		}

		/// <summary>A uniform random color between two colors.</summary>
		public static MinMaxGradient FromColors(float r0, float g0, float b0, float a0,
			float r1, float g1, float b1, float a1)
		{
			return new MinMaxGradient
			{
				Mode = MinMaxGradientMode.RandomBetweenColors,
				ColorMinR = r0, ColorMinG = g0, ColorMinB = b0, ColorMinA = a0,
				ColorMaxR = r1, ColorMaxG = g1, ColorMaxB = b1, ColorMaxA = a1,
			};
		}

		/// <summary>A gradient over normalized lifetime.</summary>
		public static MinMaxGradient FromGradient(Gradient gradient)
		{
			return new MinMaxGradient
			{
				Mode = MinMaxGradientMode.Gradient,
				GradientMin = gradient,
			};
		}

		/// <summary>A random color sampled between two gradients over normalized lifetime.</summary>
		public static MinMaxGradient FromGradients(Gradient min, Gradient max)
		{
			return new MinMaxGradient
			{
				Mode = MinMaxGradientMode.RandomBetweenGradients,
				GradientMin = min,
				GradientMax = max,
			};
		}

		/// <summary>A random color picked uniformly from the gradient's color keys.</summary>
		public static MinMaxGradient FromRandomColor(Gradient gradient)
		{
			return new MinMaxGradient
			{
				Mode = MinMaxGradientMode.RandomColor,
				GradientMin = gradient,
			};
		}

		/// <summary>Opaque white.</summary>
		public static MinMaxGradient White()
		{
			return FromColor(1f, 1f, 1f, 1f);
		}
	}
}
