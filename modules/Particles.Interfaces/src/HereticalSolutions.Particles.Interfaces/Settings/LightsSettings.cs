using System;
using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A single light to place in the world this frame, derived from a particle.
	/// The host driver turns these into pooled light objects.
	/// </summary>
	public readonly struct ParticleLightDescriptor
	{
		public readonly Vector3 Position;
		public readonly Vector4 Color;
		public readonly float Intensity;
		public readonly float Range;

		public ParticleLightDescriptor(Vector3 position, Vector4 color, float intensity, float range)
		{
			Position = position;
			Color = color;
			Intensity = intensity;
			Range = range;
		}
	}

	/// <summary>
	/// Lights module: emit a real light from a capped subset of particles. Expensive per
	/// light, so strictly capped. The core emits light descriptors; the driver pools lights.
	/// </summary>
	[Serializable]
	public struct LightsSettings
	{
		public bool Enabled;

		/// <summary>Fraction of alive particles that get a light [0..1] (first-N after sort).</summary>
		public float Ratio;

		/// <summary>Hard cap on simultaneously-placed lights.</summary>
		public int MaxLights;

		/// <summary>Light intensity (× particle color).</summary>
		public MinMaxCurve Intensity;

		/// <summary>Light range.</summary>
		public MinMaxCurve Range;

		/// <summary>Whether the light color follows the particle color.</summary>
		public bool UseParticleColor;

		public static LightsSettings Default
		{
			get
			{
				return new LightsSettings
				{
					Enabled = false,
					Ratio = 0.1f,
					MaxLights = 8,
					Intensity = MinMaxCurve.FromConstant(1f),
					Range = MinMaxCurve.FromConstant(3f),
					UseParticleColor = true,
				};
			}
		}
	}
}
