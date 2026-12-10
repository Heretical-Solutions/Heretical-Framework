using System;

namespace HereticalSolutions.Particles
{
	/// <summary>Limit velocity over lifetime: caps speed and/or applies drag (dampen).</summary>
	[Serializable]
	public struct LimitVelocitySettings
	{
		public bool Enabled;

		/// <summary>Maximum speed over normalized lifetime (particles are clamped to this).</summary>
		public MinMaxCurve Magnitude;

		/// <summary>Drag coefficient [0..1]: fraction of velocity removed per second.</summary>
		public float Dampen;

		public static LimitVelocitySettings Default
		{
			get
			{
				return new LimitVelocitySettings
				{
					Enabled = false,
					Magnitude = MinMaxCurve.FromConstant(1f),
					Dampen = 0f,
				};
			}
		}
	}
}
