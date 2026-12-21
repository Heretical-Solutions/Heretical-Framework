using System.Collections.Generic;

namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Mutable builder used by the baking layer. Produces an immutable
	/// <see cref="MSDFFontData"/> via <see cref="ToImmutable"/>.
	/// </summary>
	public sealed class MSDFFontBuilder
	{
		private readonly Dictionary<int, GlyphEntry> _glyphs = new Dictionary<int, GlyphEntry>();

		private readonly Dictionary<long, float> _kerning = new Dictionary<long, float>();

		public string FontName { get; set; } = string.Empty;

		public float DesignSize { get; set; } = 64f;

		public float LineHeight { get; set; }

		public float Ascender { get; set; }

		public float Descender { get; set; }

		public float PxRange { get; set; } = 4f;

		/// <summary>
		/// Number of duplicate-codepoint writes since build start (last write wins).
		/// </summary>
		public int DuplicatesDropped { get; private set; }

		public int GlyphCount => _glyphs.Count;

		public int KerningPairCount => _kerning.Count;

		/// <summary>Adds or overwrites a glyph entry. Duplicates are counted.</summary>
		public void AddGlyph(GlyphEntry entry)
		{
			if (_glyphs.ContainsKey(entry.Codepoint))
				DuplicatesDropped++;
			_glyphs[entry.Codepoint] = entry;
		}

		/// <summary>Adds or overwrites a kerning pair. Duplicates are counted.</summary>
		public void AddKerning(int first, int second, float offset)
		{
			long key = KerningKey.Compose(first, second);
			if (_kerning.ContainsKey(key))
				DuplicatesDropped++;
			_kerning[key] = offset;
		}

		public bool TryGetGlyph(int codepoint, out GlyphEntry entry)
		{
			return _glyphs.TryGetValue(codepoint, out entry);
		}

		/// <summary>
		/// Materializes the accumulated data into an immutable runtime font.
		/// The builder remains usable afterwards; subsequent mutations do not
		/// affect the produced instance.
		/// </summary>
		public MSDFFontData ToImmutable()
		{
			return MSDFFontData.FromDictionaries(
				FontName,
				DesignSize,
				LineHeight,
				Ascender,
				Descender,
				PxRange,
				new Dictionary<int, GlyphEntry>(_glyphs),
				new Dictionary<long, float>(_kerning),
				DuplicatesDropped);
		}

		public void Clear()
		{
			_glyphs.Clear();
			_kerning.Clear();
			DuplicatesDropped = 0;
		}
	}
}
