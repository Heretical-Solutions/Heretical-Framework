namespace HereticalSolutions.MSDF
{
	/// <summary>Per-span style flags. Faux styles are resolved in the mesh builder
	/// (bold = widened coverage threshold via a vertex channel, italic = vertex shear).</summary>
	[System.Flags]
	public enum EFontStyle
	{
		None = 0,
		Bold = 1,
		Italic = 2
	}
}
