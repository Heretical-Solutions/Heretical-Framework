namespace HereticalSolutions.Particles
{
	/// <summary>
	/// How particles are expanded into renderable geometry by a driver.
	/// </summary>
	public enum ParticleRenderMode
	{
		/// <summary>Camera-facing quad (default).</summary>
		Billboard,

		/// <summary>Quad stretched along the velocity vector.</summary>
		StretchedBillboard,

		/// <summary>Quad locked to the world XZ plane (flat, faces up).</summary>
		HorizontalBillboard,

		/// <summary>Quad locked upright, rotating around the world Y axis only.</summary>
		VerticalBillboard,

		/// <summary>A source mesh rendered per particle (transformed by position/rotation/scale).</summary>
		Mesh,
	}
}
