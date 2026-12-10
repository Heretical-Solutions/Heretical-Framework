using System;

namespace HereticalSolutions.Particles
{
	/// <summary>Inherit velocity: particles take a fraction of the emitter's velocity.</summary>
	[Serializable]
	public struct InheritVelocitySettings
	{
		public bool Enabled;

		/// <summary>Fraction of emitter velocity to inherit, over normalized lifetime.</summary>
		public MinMaxCurve Multiplier;

		public static InheritVelocitySettings Default
		{
			get
			{
				return new InheritVelocitySettings
				{
					Enabled = false,
					Multiplier = MinMaxCurve.FromConstant(0f),
				};
			}
		}
	}
}
