namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Blending hint consumed by the render driver when binding the particle material.
	/// </summary>
	public enum ParticleBlendMode
	{
		/// <summary>Standard alpha-over blending (transparent).</summary>
		AlphaBlend,

		/// <summary>Additive blending (glow/energy).</summary>
		Additive,

		/// <summary>Premultiplied alpha.</summary>
		PremultipliedAlpha,

		/// <summary>No blending (opaque cutout).</summary>
		Opaque,
	}
}
