using System;

namespace HereticalSolutions.Particles
{
	/// <summary>Force over lifetime: applies an acceleration over normalized lifetime.</summary>
	[Serializable]
	public struct ForceOverLifetimeSettings
	{
		public bool Enabled;

		public MinMaxCurve X;
		public MinMaxCurve Y;
		public MinMaxCurve Z;

		/// <summary>Whether the force is in world or local space.</summary>
		public ParticleSimulationSpace Space;

		public static ForceOverLifetimeSettings Default
		{
			get
			{
				return new ForceOverLifetimeSettings
				{
					Enabled = false,
					X = MinMaxCurve.FromConstant(0f),
					Y = MinMaxCurve.FromConstant(0f),
					Z = MinMaxCurve.FromConstant(0f),
					Space = ParticleSimulationSpace.Local,
				};
			}
		}
	}
}
