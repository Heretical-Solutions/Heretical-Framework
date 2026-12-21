namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Engine-free view of a sprite atlas entry. Implemented by the Unity-side
	/// sprite atlas asset; resolved for inline sprites (<c>&lt;sprite name=...&gt;</c>)
	/// and custom emoji bindings. All geometry is in em-units of the base font size.
	/// </summary>
	public interface ISpriteAtlas
	{
		bool TryGetSprite(string name, out SpriteEntry entry);

		/// <summary>
		/// Resolves a sprite bound to a Unicode Private Use Area codepoint (U+E000–F8FF),
		/// so plain text containing the PUA char renders the custom image inline.
		/// Implementations without bindings return false.
		/// </summary>
		bool TryGetSpriteByCodepoint(int codepoint, out SpriteEntry entry);
	}

	public readonly struct SpriteEntry
	{
		public readonly string Name;

		/// <summary>Normalized atlas UV rect.</summary>
		public readonly GlyphRect AtlasUV;

		/// <summary>Advance (width) in em-units of the base font size.</summary>
		public readonly float AdvanceEm;

		/// <summary>Height in em-units of the base font size.</summary>
		public readonly float HeightEm;

		/// <summary>Baseline offset in em-units of the base font size (added to the quad's bottom).</summary>
		public readonly float BaselineOffsetEm;

		public SpriteEntry(string name, GlyphRect atlasUV, float advanceEm, float heightEm, float baselineOffsetEm)
		{
			Name = name;
			AtlasUV = atlasUV;
			AdvanceEm = advanceEm;
			HeightEm = heightEm;
			BaselineOffsetEm = baselineOffsetEm;
		}
	}
}
