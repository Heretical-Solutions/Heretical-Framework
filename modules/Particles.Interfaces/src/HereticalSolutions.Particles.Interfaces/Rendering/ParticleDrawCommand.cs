namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A single draw instruction emitted by the core for a driver to translate.
	/// The driver resolves material/texture handles and blend mode into real
	/// pipeline state, then issues the platform draw (instanced procedural or
	/// expanded-mesh).
	/// </summary>
	public readonly struct ParticleDrawCommand
	{
		/// <summary>Index of the buffer slot previously set via SetParticleBuffer.</summary>
		public readonly int BufferSlot;

		/// <summary>Number of particles to draw.</summary>
		public readonly int ParticleCount;

		/// <summary>Billboard expansion mode.</summary>
		public readonly ParticleRenderMode RenderMode;

		/// <summary>Opaque material handle (driver-resolved).</summary>
		public readonly int MaterialHandle;

		/// <summary>Opaque texture handle (driver-resolved).</summary>
		public readonly int TextureHandle;

		/// <summary>Blend hint for the driver.</summary>
		public readonly ParticleBlendMode BlendMode;

		/// <summary>World-space bounds of the drawn particles (for culling).</summary>
		public readonly System.Numerics.Vector3 BoundsMin;
		public readonly System.Numerics.Vector3 BoundsMax;

		/// <summary>Renderer length/velocity scale for stretched billboards.</summary>
		public readonly float LengthScale;
		public readonly float VelocityScale;

		/// <summary>Pivot offset for billboards.</summary>
		public readonly System.Numerics.Vector2 Pivot;

		public ParticleDrawCommand(
			int bufferSlot,
			int particleCount,
			ParticleRenderMode renderMode,
			int materialHandle,
			int textureHandle,
			ParticleBlendMode blendMode,
			System.Numerics.Vector3 boundsMin,
			System.Numerics.Vector3 boundsMax,
			float lengthScale,
			float velocityScale,
			System.Numerics.Vector2 pivot)
		{
			BufferSlot = bufferSlot;
			ParticleCount = particleCount;
			RenderMode = renderMode;
			MaterialHandle = materialHandle;
			TextureHandle = textureHandle;
			BlendMode = blendMode;
			BoundsMin = boundsMin;
			BoundsMax = boundsMax;
			LengthScale = lengthScale;
			VelocityScale = velocityScale;
			Pivot = pivot;
		}
	}
}
