using System.Collections.Generic;
using System.Text;

namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Charset construction: preset ranges, custom strings/ranges, surrogate decoding,
	/// control filtering, dedupe. Engine-free.
	/// </summary>
	public static class CharsetPresets
	{
		/// <summary>ASCII printable (0x20–0x7E).</summary>
		public static readonly (uint From, uint To) AsciiPrintable = (0x20, 0x7E);

		/// <summary>Latin-1 Supplement (0xA0–0xFF).</summary>
		public static readonly (uint From, uint To) Latin1Supplement = (0xA0, 0xFF);

		/// <summary>Cyrillic (0x0400–0x04FF).</summary>
		public static readonly (uint From, uint To) Cyrillic = (0x0400, 0x04FF);

		/// <summary>General emoji block (U+1F600–U+1F64F).</summary>
		public static readonly (uint From, uint To) EmojiGeneral = (0x1F600, 0x1F64F);

		/// <summary>ASCII printable as a codepoint array.</summary>
		public static uint[] Ascii()
		{
			return FromRanges(AsciiPrintable);
		}

		/// <summary>Union of ranges, deduplicated, sorted.</summary>
		public static uint[] FromRanges(params (uint From, uint To)[] ranges)
		{
			var set = new SortedSet<uint>();
			foreach (var (from, to) in ranges)
			{
				for (uint cp = from; cp <= to; cp++)
				{
					if (IsAllowed(cp))
						set.Add(cp);
				}
			}
			var result = new uint[set.Count];
			set.CopyTo(result);
			return result;
		}

		/// <summary>
		/// Resolves a UTF-16 string into codepoints: surrogate pairs decoded, unpaired
		/// surrogates dropped, control chars filtered (tab and newline kept).
		/// </summary>
		public static uint[] FromString(string text)
		{
			if (string.IsNullOrEmpty(text))
				return System.Array.Empty<uint>();

			var set = new SortedSet<uint>();
			int i = 0;
			while (i < text.Length)
			{
				uint cp = text[i];
				if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
				{
					cp = (uint)char.ConvertToUtf32(text[i], text[i + 1]);
					i += 2;
				}
				else
				{
					if (char.IsSurrogate(text[i]))
					{
						i++;
						continue; // unpaired surrogate dropped
					}
					i++;
				}

				if (IsAllowed(cp))
					set.Add(cp);
			}
			var result = new uint[set.Count];
			set.CopyTo(result);
			return result;
		}

		/// <summary>Union of ranges and a custom string.</summary>
		public static uint[] Combine(string custom, params (uint From, uint To)[] ranges)
		{
			var set = new SortedSet<uint>();
			foreach (var cp in FromRanges(ranges))
				set.Add(cp);
			foreach (var cp in FromString(custom ?? ""))
				set.Add(cp);
			var result = new uint[set.Count];
			set.CopyTo(result);
			return result;
		}

		/// <summary>Control chars are filtered except tab and newline.</summary>
		public static bool IsAllowed(uint cp)
		{
			if (cp == '\t' || cp == '\n')
				return true;
			if (cp > 0x10FFFF)
				return false;
			// C0/C1 controls
			if (cp < 0x20 || (cp >= 0x7F && cp <= 0x9F))
				return false;
			return true;
		}
	}
}
