using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Rotation by speed: adds an angular velocity sampled on current speed, remapped into
	/// [MinSpeed..MaxSpeed] → [0..1].
	/// </summary>
	[Serializable]
	public struct RotationBySpeedSettings
	{
		public bool Enabled;

		/// <summary>Angular velocity (rad/s) sampled by normalized speed.</summary>
		public MinMaxCurve AngularVelocity;

		/// <summary>Speed at which the curve samples t=0.</summary>
		public float MinSpeed;

		/// <summary>Speed at which the curve samples t=1.</summary>
		public float MaxSpeed;

		public static RotationBySpeedSettings Default
		{
			get
			{
				return new RotationBySpeedSettings
				{
					Enabled = false,
					AngularVelocity = MinMaxCurve.FromConstant(0f),
					MinSpeed = 0f,
					MaxSpeed = 1f,
				};
			}
		}
	}
}
