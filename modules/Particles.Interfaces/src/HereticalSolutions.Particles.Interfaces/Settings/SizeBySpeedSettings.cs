using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Size by speed: scales the particle size by a curve sampled on current speed,
	/// remapped into [MinSpeed..MaxSpeed] → [0..1].
	/// </summary>
	[Serializable]
	public struct SizeBySpeedSettings
	{
		public bool Enabled;

		/// <summary>Size multiplier curve sampled by normalized speed.</summary>
		public MinMaxCurve Size;

		/// <summary>Speed at which the curve samples t=0.</summary>
		public float MinSpeed;

		/// <summary>Speed at which the curve samples t=1.</summary>
		public float MaxSpeed;

		public static SizeBySpeedSettings Default
		{
			get
			{
				return new SizeBySpeedSettings
				{
					Enabled = false,
					Size = MinMaxCurve.FromConstant(1f),
					MinSpeed = 0f,
					MaxSpeed = 1f,
				};
			}
		}
	}
}
