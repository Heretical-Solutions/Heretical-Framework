using System;
using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Renderer module: how particles become geometry. The driver consumes these
	/// settings plus the live particle buffer to emit render commands.
	/// </summary>
	[Serializable]
	public struct RendererSettings
	{
		public bool Enabled;

		/// <summary>Billboard expansion mode.</summary>
		public ParticleRenderMode RenderMode;

		/// <summary>Sort ordering applied before emission (matters for transparency).</summary>
		public ParticleSortMode SortMode;

		/// <summary>Opaque handle to a material/shader in the host's registry (driver-resolved).</summary>
		public int MaterialHandle;

		/// <summary>Opaque handle to a texture in the host's registry (driver-resolved).</summary>
		public int TextureHandle;

		/// <summary>Opaque handle to a source mesh in the host's registry (driver-resolved).
		/// Used only when RenderMode = Mesh.</summary>
		public int MeshHandle;

		/// <summary>Blend hint consumed by the driver (opaque / additive / alpha-blend).</summary>
		public ParticleBlendMode BlendMode;

		/// <summary>Pixels/units floor on on-screen particle size (clamps tiny particles).</summary>
		public float MinParticleSize;

		/// <summary>Pixels/units ceiling on on-screen particle size (clamps huge particles).</summary>
		public float MaxParticleSize;

		/// <summary>Pivot offset applied to the billboard quad (0.5,0.5 = centered).</summary>
		public Vector2 Pivot;

		/// <summary>Length scale for stretched billboards.</summary>
		public float LengthScale;

		/// <summary>Velocity scale for stretched billboards.</summary>
		public float VelocityScale;

		public static RendererSettings Default
		{
			get
			{
				return new RendererSettings
				{
					Enabled = true,
					RenderMode = ParticleRenderMode.Billboard,
					SortMode = ParticleSortMode.None,
					MaterialHandle = 0,
					TextureHandle = 0,
					BlendMode = ParticleBlendMode.AlphaBlend,
					MinParticleSize = 0f,
					MaxParticleSize = float.MaxValue,
					Pivot = new Vector2(0.5f, 0.5f),
					LengthScale = 1f,
					VelocityScale = 0f,
				};
			}
		}
	}
}
