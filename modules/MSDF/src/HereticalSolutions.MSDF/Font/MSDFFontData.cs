using System.Collections.Generic;

namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Immutable runtime font data backing <see cref="IReadOnlyMSDFFont"/>.
	/// Construct via <see cref="MSDFFontBuilder"/> or <see cref="FromArrays"/>.
	/// </summary>
	public sealed class MSDFFontData : IReadOnlyMSDFFont
	{
		private readonly Dictionary<int, GlyphEntry> _glyphs;

		private readonly Dictionary<long, float> _kerning;

		private MSDFFontData(
			string fontName,
			float designSize,
			float lineHeight,
			float ascender,
			float descender,
			float pxRange,
			Dictionary<int, GlyphEntry> glyphs,
			Dictionary<long, float> kerning,
			int duplicatesDropped)
		{
			FontName = fontName;
			DesignSize = designSize;
			LineHeight = lineHeight;
			Ascender = ascender;
			Descender = descender;
			PxRange = pxRange;
			_glyphs = glyphs;
			_kerning = kerning;
			DuplicatesDropped = duplicatesDropped;
		}

		public string FontName { get; }

		public float DesignSize { get; }

		public float LineHeight { get; }

		public float Ascender { get; }

		public float Descender { get; }

		public float PxRange { get; }

		public int GlyphCount => _glyphs.Count;

		public int KerningPairCount => _kerning.Count;

		/// <summary>
		/// Number of duplicate-codepoint entries dropped while building (last write wins).
		/// Non-zero indicates a malformed bake and should be surfaced, not hidden.
		/// </summary>
		public int DuplicatesDropped { get; }

		public bool TryGetGlyph(int codepoint, out GlyphEntry glyph)
		{
			return _glyphs.TryGetValue(codepoint, out glyph);
		}

		public float GetKerning(int first, int second)
		{
			return _kerning.TryGetValue(KerningKey.Compose(first, second), out float value)
				? value
				: 0f;
		}

		public bool Supports(int codepoint)
		{
			return _glyphs.ContainsKey(codepoint);
		}

		/// <summary>
		/// Flattens glyphs into a parallel-index array for serialization
		/// (Unity assets store flat arrays; dictionaries are rebuilt on load).
		/// </summary>
		public GlyphEntry[] ToGlyphArray()
		{
			var array = new GlyphEntry[_glyphs.Count];
			int i = 0;
			foreach (var pair in _glyphs)
				array[i++] = pair.Value;
			return array;
		}

		/// <summary>
		/// Flattens kerning pairs into parallel key/value arrays for serialization.
		/// </summary>
		public void ToKerningArrays(out long[] keys, out float[] values)
		{
			keys = new long[_kerning.Count];
			values = new float[_kerning.Count];
			int i = 0;
			foreach (var pair in _kerning)
			{
				keys[i] = pair.Key;
				values[i] = pair.Value;
				i++;
			}
		}

		/// <summary>
		/// Rebuilds immutable font data from flat serialized arrays.
		/// Duplicate codepoints/keys are last-write-wins and counted in
		/// <see cref="DuplicatesDropped"/>.
		/// </summary>
		public static MSDFFontData FromArrays(
			string fontName,
			float designSize,
			float lineHeight,
			float ascender,
			float descender,
			float pxRange,
			GlyphEntry[] glyphs,
			long[] kerningKeys,
			float[] kerningValues)
		{
			var glyphDict = new Dictionary<int, GlyphEntry>();
			int duplicates = 0;
			if (glyphs != null)
			{
				foreach (var entry in glyphs)
				{
					if (glyphDict.ContainsKey(entry.Codepoint))
						duplicates++;
					glyphDict[entry.Codepoint] = entry;
				}
			}

			var kerningDict = new Dictionary<long, float>();
			if (kerningKeys != null && kerningValues != null)
			{
				int count = kerningKeys.Length < kerningValues.Length
					? kerningKeys.Length
					: kerningValues.Length;
				for (int i = 0; i < count; i++)
				{
					if (kerningDict.ContainsKey(kerningKeys[i]))
						duplicates++;
					kerningDict[kerningKeys[i]] = kerningValues[i];
				}
			}

			return new MSDFFontData(
				fontName,
				designSize,
				lineHeight,
				ascender,
				descender,
				pxRange,
				glyphDict,
				kerningDict,
				duplicates);
		}

		internal static MSDFFontData FromDictionaries(
			string fontName,
			float designSize,
			float lineHeight,
			float ascender,
			float descender,
			float pxRange,
			Dictionary<int, GlyphEntry> glyphs,
			Dictionary<long, float> kerning,
			int duplicatesDropped)
		{
			return new MSDFFontData(
				fontName,
				designSize,
				lineHeight,
				ascender,
				descender,
				pxRange,
				glyphs,
				kerning,
				duplicatesDropped);
		}
	}
}
