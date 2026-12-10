namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Depth/age ordering applied to alive particles before render-command emission.
	/// Relevant for alpha-blended (transparent) materials; opaque/additive often use None.
	/// </summary>
	public enum ParticleSortMode
	{
		/// <summary>No sorting; emission order. Cheapest.</summary>
		None,

		/// <summary>Sort by distance to camera, far-to-near (correct alpha blending).</summary>
		ByDepth,

		/// <summary>Oldest particles render in front.</summary>
		OldestInFront,

		/// <summary>Youngest particles render in front.</summary>
		YoungestInFront,
	}
}
