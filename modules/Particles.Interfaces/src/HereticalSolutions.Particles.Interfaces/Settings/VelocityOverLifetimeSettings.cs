using System;
using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>Velocity over lifetime: adds a velocity offset over normalized lifetime.</summary>
	[Serializable]
	public struct VelocityOverLifetimeSettings
	{
		public bool Enabled;

		/// <summary>Velocity offset along X over normalized lifetime.</summary>
		public MinMaxCurve X;

		/// <summary>Velocity offset along Y over normalized lifetime.</summary>
		public MinMaxCurve Y;

		/// <summary>Velocity offset along Z over normalized lifetime.</summary>
		public MinMaxCurve Z;

		/// <summary>Speed multiplier over normalized lifetime.</summary>
		public MinMaxCurve SpeedModifier;

		/// <summary>Whether the velocity offset is in world or local space.</summary>
		public ParticleSimulationSpace Space;

		public static VelocityOverLifetimeSettings Default
		{
			get
			{
				return new VelocityOverLifetimeSettings
				{
					Enabled = false,
					X = MinMaxCurve.FromConstant(0f),
					Y = MinMaxCurve.FromConstant(0f),
					Z = MinMaxCurve.FromConstant(0f),
					SpeedModifier = MinMaxCurve.FromConstant(1f),
					Space = ParticleSimulationSpace.Local,
				};
			}
		}
	}
}
