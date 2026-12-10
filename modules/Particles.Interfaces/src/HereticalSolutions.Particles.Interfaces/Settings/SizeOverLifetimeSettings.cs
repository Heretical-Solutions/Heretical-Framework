using System;

namespace HereticalSolutions.Particles
{
	/// <summary>Size over lifetime: multiplies the start size by a curve.</summary>
	[Serializable]
	public struct SizeOverLifetimeSettings
	{
		public bool Enabled;

		/// <summary>Curve sampled over normalized lifetime; multiplied with start size.</summary>
		public MinMaxCurve Size;

		/// <summary>Optional per-axis control (uses same curve; reserved for future XYZ split).</summary>
		public bool SeparateAxes;

		public static SizeOverLifetimeSettings Default
		{
			get
			{
				return new SizeOverLifetimeSettings
				{
					Enabled = false,
					Size = MinMaxCurve.FromCurve(FloatCurve.One()),
					SeparateAxes = false,
				};
			}
		}
	}
}
