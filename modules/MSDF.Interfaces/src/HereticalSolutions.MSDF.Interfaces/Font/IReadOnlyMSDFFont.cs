namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Read-only runtime view of a baked MSDF font. Safe to share across components
	/// and threads; no post-bake mutation exists.
	/// </summary>
	public interface IReadOnlyMSDFFont
	{
		string FontName { get; }

		/// <summary>Pixel size used at bake time; layout scale = fontSize / DesignSize.</summary>
		float DesignSize { get; }

		/// <summary>Line height in em-space at design size.</summary>
		float LineHeight { get; }

		/// <summary>Ascender in em-space (positive above baseline).</summary>
		float Ascender { get; }

		/// <summary>Descender in em-space (negative below baseline).</summary>
		float Descender { get; }

		/// <summary>Distance range in atlas texels used at bake time; flows to the material.</summary>
		float PxRange { get; }

		int GlyphCount { get; }

		/// <summary>Kerning pair count.</summary>
		int KerningPairCount { get; }

		bool TryGetGlyph(int codepoint, out GlyphEntry glyph);

		/// <summary>Kerning offset in em-space between two codepoints; 0 when absent.</summary>
		float GetKerning(int first, int second);

		bool Supports(int codepoint);

		/// <summary>Flattened glyph array for serialization (dictionary is rebuilt on load).</summary>
		GlyphEntry[] ToGlyphArray();

		/// <summary>Flattened kerning pair arrays for serialization.</summary>
		void ToKerningArrays(out long[] keys, out float[] values);
	}
}
