using System;

namespace HereticalSolutions.Particles
{
	/// <summary>Color over lifetime: multiplies the start color by a gradient.</summary>
	[Serializable]
	public struct ColorOverLifetimeSettings
	{
		public bool Enabled;

		/// <summary>Gradient sampled over normalized lifetime; multiplied with start color.</summary>
		public MinMaxGradient Gradient;

		public static ColorOverLifetimeSettings Default
		{
			get
			{
				return new ColorOverLifetimeSettings
				{
					Enabled = false,
					Gradient = MinMaxGradient.FromGradient(Particles.Gradient.White()),
				};
			}
		}
	}
}
