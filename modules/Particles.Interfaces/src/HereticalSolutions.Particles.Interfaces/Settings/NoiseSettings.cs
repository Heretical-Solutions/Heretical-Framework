using System;

namespace HereticalSolutions.Particles
{
	/// <summary>Noise module: applies curl/Perlin turbulence to particle positions/velocity.</summary>
	[Serializable]
	public struct NoiseSettings
	{
		public bool Enabled;

		/// <summary>Noise force strength (how strongly particles are displaced).</summary>
		public MinMaxCurve Strength;

		/// <summary>Spatial frequency (higher = tighter curls).</summary>
		public float Frequency;

		/// <summary>How fast the noise field scrolls over time.</summary>
		public float ScrollSpeed;

		/// <summary>Octave count via <see cref="NoiseQuality"/>.</summary>
		public NoiseQuality Quality;

		/// <summary>Whether higher octaves contribute proportionally less (damping).</summary>
		public bool OctaveDamping;

		/// <summary>Direct position displacement amount (independent of velocity path).</summary>
		public MinMaxCurve PositionAmount;

		public static NoiseSettings Default
		{
			get
			{
				return new NoiseSettings
				{
					Enabled = false,
					Strength = MinMaxCurve.FromConstant(1f),
					Frequency = 0.5f,
					ScrollSpeed = 0f,
					Quality = NoiseQuality.Medium,
					OctaveDamping = true,
					PositionAmount = MinMaxCurve.FromConstant(0f),
				};
			}
		}
	}
}
