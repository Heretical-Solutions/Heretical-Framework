using System.Threading;

namespace HereticalSolutions.MSDF
{
	/// <summary>Configuration for one atlas bake.</summary>
	public class AtlasBakeSettings
	{
		/// <summary>Absolute path to a .ttf/.otf font file.</summary>
		public string FontFilePath;

		/// <summary>Pixel size glyphs are baked at (the font's design size).</summary>
		public int FontSize = 64;

		/// <summary>Hard ceiling for atlas side length.</summary>
		public int MaxAtlasSize = 4096;

		/// <summary>Auto-fit starts here and doubles the side until the pack succeeds.</summary>
		public int InitialAtlasSize = 256;

		/// <summary>Distance range in texels. Stored on the font asset; flows to the material.</summary>
		public float PxRange = 4f;

		public int Spacing = 1;

		public int OuterPadding = 1;

		/// <summary>Resolved charset as raw codepoints (use <c>CharsetPresets</c>).</summary>
		public uint[] Codepoints;

		/// <summary>
		/// Cap on kerning pairs extracted per glyph, keeping the largest-magnitude
		/// pairs. Bounds the O(n²) brute-force walk for large charsets.
		/// </summary>
		public int MaxKerningPairsPerGlyph = 64;

		/// <summary>Edge coloring angle threshold (msdfgen default 3.0).</summary>
		public double AngleThreshold = 3.0;

		/// <summary>
		/// Deterministic edge-coloring seed (golden-ratio constant, matches msdfgen's
		/// documented determinism).
		/// </summary>
		public ulong EdgeColoringSeed = 6180339887498948480;

		public CancellationToken Cancellation;

		/// <summary>0..1 progress; null-safe.</summary>
		public System.IProgress<float> Progress;

		public AtlasBakeSettings Clone()
		{
			var copy = (AtlasBakeSettings)MemberwiseClone();
			copy.Codepoints = Codepoints != null ? (uint[])Codepoints.Clone() : null;
			return copy;
		}
	}
}
