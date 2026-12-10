using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Color by speed: multiplies/lerps the particle color by a gradient sampled on the
	/// particle's current speed, remapped into [MinSpeed..MaxSpeed] → [0..1].
	/// </summary>
	[Serializable]
	public struct ColorBySpeedSettings
	{
		public bool Enabled;

		/// <summary>Gradient sampled by normalized speed.</summary>
		public MinMaxGradient Gradient;

		/// <summary>Speed at which the gradient samples its start (t=0).</summary>
		public float MinSpeed;

		/// <summary>Speed at which the gradient samples its end (t=1).</summary>
		public float MaxSpeed;

		public static ColorBySpeedSettings Default
		{
			get
			{
				return new ColorBySpeedSettings
				{
					Enabled = false,
					Gradient = MinMaxGradient.White(),
					MinSpeed = 0f,
					MaxSpeed = 1f,
				};
			}
		}
	}
}
