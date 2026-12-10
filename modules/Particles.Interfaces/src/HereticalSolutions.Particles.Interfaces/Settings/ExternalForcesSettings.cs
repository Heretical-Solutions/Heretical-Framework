using System;
using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// External forces: simple global fields applied to particles as acceleration — a
	/// constant wind and an optional point attraction/repulsion. This is the framework-facing
	/// hook for richer force-field integration later.
	/// </summary>
	[Serializable]
	public struct ExternalForcesSettings
	{
		public bool Enabled;

		/// <summary>Constant wind acceleration (world units/s^2).</summary>
		public Vector3 Wind;

		/// <summary>Point to attract toward (or repel from if strength is negative).</summary>
		public Vector3 AttractionPoint;

		/// <summary>Attraction acceleration magnitude (negative = repel).</summary>
		public float AttractionStrength;

		/// <summary>Falloff radius for the attraction point (0 = infinite/uniform).</summary>
		public float AttractionRadius;

		public static ExternalForcesSettings Default
		{
			get
			{
				return new ExternalForcesSettings
				{
					Enabled = false,
					Wind = Vector3.Zero,
					AttractionPoint = Vector3.Zero,
					AttractionStrength = 0f,
					AttractionRadius = 0f,
				};
			}
		}
	}
}
