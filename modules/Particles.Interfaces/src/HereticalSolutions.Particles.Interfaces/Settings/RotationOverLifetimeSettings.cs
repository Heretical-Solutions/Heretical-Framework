using System;

namespace HereticalSolutions.Particles
{
	/// <summary>Rotation over lifetime: adds angular velocity (radians/sec) sampled from a curve.</summary>
	[Serializable]
	public struct RotationOverLifetimeSettings
	{
		public bool Enabled;

		/// <summary>Angular velocity in radians/sec over normalized lifetime.</summary>
		public MinMaxCurve AngularVelocity;

		public static RotationOverLifetimeSettings Default
		{
			get
			{
				return new RotationOverLifetimeSettings
				{
					Enabled = false,
					AngularVelocity = MinMaxCurve.FromConstant(0f),
				};
			}
		}
	}
}
