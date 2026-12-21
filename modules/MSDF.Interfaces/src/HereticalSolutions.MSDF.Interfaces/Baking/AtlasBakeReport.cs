namespace HereticalSolutions.MSDF
{
	/// <summary>Outcome of a bake attempt. Never throws for user-facing failures.</summary>
	public class AtlasBakeReport
	{
		public bool Success;

		/// <summary>Null on success; descriptive message otherwise.</summary>
		public string Error;

		public int GlyphsBaked;

		public int AtlasWidth;

		public int AtlasHeight;

		/// <summary>Used texels / total texels (0..1).</summary>
		public float Coverage;

		public int KerningPairCount;

		/// <summary>Pairs dropped by the per-glyph cap.</summary>
		public int KerningPairsCapped;

		public uint[] UnsupportedCodepoints;

		public System.TimeSpan Duration;
	}
}
