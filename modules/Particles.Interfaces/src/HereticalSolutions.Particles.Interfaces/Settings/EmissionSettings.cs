using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Emission module: rate-based and burst-based spawning.
	/// </summary>
	[Serializable]
	public struct EmissionSettings
	{
		public bool Enabled;

		/// <summary>Particles per second, continuously.</summary>
		public MinMaxCurve RateOverTime;

		/// <summary>Particles per world unit of emitter travel (requires world-space tracking).</summary>
		public MinMaxCurve RateOverDistance;

		/// <summary>Discrete spawn events at scheduled times.</summary>
		public ParticleBurst[] Bursts;

		public static EmissionSettings Default
		{
			get
			{
				return new EmissionSettings
				{
					Enabled = true,
					RateOverTime = MinMaxCurve.FromConstant(10f),
					RateOverDistance = MinMaxCurve.FromConstant(0f),
					Bursts = new ParticleBurst[0],
				};
			}
		}
	}
}
