namespace HereticalSolutions.MSDF
{
	/// <summary>Vertical anchoring of the whole text block.</summary>
	public enum VerticalAnchor
	{
		/// <summary>Block top edge at y = 0.</summary>
		Top,

		/// <summary>Block vertically centered on y = 0.</summary>
		Middle,

		/// <summary>Block bottom edge at y = 0.</summary>
		Bottom,

		/// <summary>First line's baseline at y = 0 (legacy-compatible default).</summary>
		Baseline
	}
}
