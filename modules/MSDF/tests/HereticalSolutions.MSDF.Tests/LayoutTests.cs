using System.Collections.Generic;
using NUnit.Framework;

namespace HereticalSolutions.MSDF.Tests
{
	/// <summary>Stub font with hand-picked metrics (mirrors the standalone harness).</summary>
	internal sealed class StubFont : IReadOnlyMSDFFont
	{
		public string FontName => "Stub";
		public float DesignSize => 32f;
		public float LineHeight => 1.2f;
		public float Ascender => 0.8f;
		public float Descender => -0.2f;
		public float PxRange => 4f;
		public int GlyphCount => 5;
		public int KerningPairCount => 1;

		public bool TryGetGlyph(int codepoint, out GlyphEntry glyph)
		{
			switch (codepoint)
			{
				case ' ':
					glyph = new GlyphEntry(' ', 0.25f, GlyphRect.Zero, GlyphRect.Zero, false);
					return true;
				case 'a':
					glyph = new GlyphEntry('a', 0.5f,
						new GlyphRect(0f, 0f, 0.5f, 0.7f),
						new GlyphRect(0f, 0f, 0.5f, 0.5f), true);
					return true;
				case 'b':
					glyph = new GlyphEntry('b', 0.5f,
						new GlyphRect(0f, 0f, 0.5f, 0.7f),
						new GlyphRect(0.5f, 0f, 1f, 0.5f), true);
					return true;
				case 0x2026:
					glyph = new GlyphEntry(0x2026, 0.5f,
						new GlyphRect(0f, 0f, 0.5f, 0.2f),
						new GlyphRect(0f, 0.5f, 0.5f, 1f), true);
					return true;
				case '.':
					glyph = new GlyphEntry('.', 0.2f,
						new GlyphRect(0f, 0f, 0.2f, 0.2f),
						new GlyphRect(0.5f, 0.5f, 0.6f, 0.6f), true);
					return true;
				default:
					glyph = default;
					return false;
			}
		}

		public float GetKerning(int first, int second)
		{
			return (first == 'a' && second == 'b') ? -0.1f : 0f;
		}


		public GlyphEntry[] ToGlyphArray()
		{
			return new[] {
				new GlyphEntry(' ', 0.25f, GlyphRect.Zero, GlyphRect.Zero, false),
				new GlyphEntry('a', 0.5f, new GlyphRect(0,0,0.5f,0.7f), new GlyphRect(0,0,0.5f,0.5f), true),
				new GlyphEntry('b', 0.5f, new GlyphRect(0,0,0.5f,0.7f), new GlyphRect(0.5f,0,1f,0.5f), true),
				new GlyphEntry(0x2026, 0.5f, new GlyphRect(0,0,0.5f,0.2f), new GlyphRect(0,0.5f,0.5f,1f), true),
				new GlyphEntry('.', 0.2f, new GlyphRect(0,0,0.2f,0.2f), new GlyphRect(0.5f,0.5f,0.6f,0.6f), true)
			};
		}

		public void ToKerningArrays(out long[] keys, out float[] values)
		{
			keys = new[] { KerningKey.Compose('a', 'b') };
			values = new[] { -0.1f };
		}

		public bool Supports(int codepoint) => TryGetGlyph(codepoint, out _);
	}

	internal sealed class ListGlyphSink : ITextGlyphSink
	{
		public readonly List<PositionedGlyph> Glyphs = new List<PositionedGlyph>();

		public void Prepare(int capacityHint)
		{
			Glyphs.Clear();
			if (Glyphs.Capacity < capacityHint)
				Glyphs.Capacity = capacityHint;
		}

		public void Write(in PositionedGlyph glyph) => Glyphs.Add(glyph);
	}

	[TestFixture]
	public class LayoutTests
	{
		private TextLayouter _layouter;
		private StubFont _font;
		private ListGlyphSink _sink;

		[SetUp]
		public void SetUp()
		{
			_layouter = new TextLayouter();
			_font = new StubFont();
			_sink = new ListGlyphSink();
		}

		private TextLayoutResult Run(string text, TextLayoutSettings settings, float fontSize = 32f)
		{
			return _layouter.Layout(text, _font, fontSize, in settings, _sink);
		}

		[Test]
		public void EmptyText_ReturnsZeroResult()
		{
			var r1 = Run(null, TextLayoutSettings.Default);
			Assert.AreEqual(0, r1.GlyphCount);
			Assert.AreEqual(0, r1.LineCount);

			var r2 = Run("", TextLayoutSettings.Default);
			Assert.AreEqual(0, r2.GlyphCount);
			Assert.AreEqual(0, r2.LineCount);
		}

		[Test]
		public void BasicKerning_AdvancesPenButNotQuads()
		{
			// Kerning moves the pen; each glyph's quad is relative to its own pen position.
			var r = Run("ab", TextLayoutSettings.Default);

			Assert.AreEqual(2, r.GlyphCount);
			Assert.AreEqual(1, r.LineCount);
			Assert.AreEqual(0.9f, r.TotalWidth, 1e-3f);

			Assert.AreEqual(0f, _sink.Glyphs[0].Quad.XMin, 1e-3f);
			Assert.AreEqual(0.5f, _sink.Glyphs[0].Quad.XMax, 1e-3f);
			Assert.AreEqual(0.5f, _sink.Glyphs[1].Quad.XMin, 1e-3f);
			Assert.AreEqual(1.0f, _sink.Glyphs[1].Quad.XMax, 1e-3f);
		}

		[Test]
		public void Crlf_BreaksOnce_CarriageReturnIgnored()
		{
			var r = Run("a\r\nb", TextLayoutSettings.Default);

			Assert.AreEqual(2, r.LineCount);
			Assert.AreEqual(2, r.GlyphCount);
			Assert.AreEqual(3, _sink.Glyphs[1].SourceIndex);
			Assert.AreEqual(-0.5f, _sink.Glyphs[1].Quad.YMax, 1e-3f); // baseline −1.2 + .7
		}

		[Test]
		public void TrailingNewline_ProducesEmptyLine_AffectingHeightOnly()
		{
			var r = Run("a\n", TextLayoutSettings.Default);

			Assert.AreEqual(2, r.LineCount);
			Assert.AreEqual(1, r.GlyphCount);
			Assert.AreEqual(2.2f, r.TotalHeight, 1e-3f); // 1.0 + 1.2
		}

		[Test]
		public void Kerning_DoesNotCrossLineBreaks()
		{
			var r = Run("aa\nba", TextLayoutSettings.Default);

			Assert.AreEqual(4, r.GlyphCount);
			Assert.AreEqual(0f, _sink.Glyphs[2].Quad.XMin, 1e-3f); // line-1 'b' unkerned
			Assert.AreEqual(1.0f, r.TotalWidth, 1e-3f);
		}

		[Test]
		public void WordWrap_BreaksAfterLastSpace_ConsumingIt()
		{
			var s = TextLayoutSettings.Default;
			s.MaxLineWidth = 0.9f;

			var r = Run("a a", s);

			Assert.AreEqual(2, r.LineCount);
			Assert.AreEqual(2, r.GlyphCount);
			Assert.AreEqual(0.5f, r.TotalWidth, 1e-3f);
		}

		[Test]
		public void MidWordBreak_WhenNoBreakPointExists()
		{
			var s = TextLayoutSettings.Default;
			s.MaxLineWidth = 1.0f;

			var r = Run("aaaaa", s);

			Assert.AreEqual(3, r.LineCount); // aa / aa / a
			Assert.AreEqual(1.0f, r.TotalWidth, 1e-3f);
		}

		[Test]
		public void NoWordWrap_BreaksAnywhere()
		{
			var s = TextLayoutSettings.Default;
			s.MaxLineWidth = 0.9f;
			s.WordWrap = false;

			var r = Run("a a", s);

			Assert.AreEqual(2, r.LineCount);
			Assert.AreEqual(0.75f, r.TotalWidth, 1e-3f); // "a " then "a"
		}

		[Test]
		public void LineStartBreakChars_AreCollapsed()
		{
			// The tab exceeds the limit, opens a new line as a break char, is consumed.
			var s = TextLayoutSettings.Default;
			s.MaxLineWidth = 1.4f;

			var r = Run("a\ta", s);

			Assert.AreEqual(2, r.LineCount);
			Assert.AreEqual(2, r.GlyphCount); // both 'a's render
			Assert.AreEqual(1, _sink.Glyphs[1].LineIndex);
		}

		[Test]
		public void Alignment_OffsetsPerLineWidth()
		{
			var s = TextLayoutSettings.Default;
			s.Horizontal = HorizontalAlign.Center;
			Run("a", s);
			Assert.AreEqual(-0.25f, _sink.Glyphs[0].Quad.XMin, 1e-3f);
			Assert.AreEqual(0.25f, _sink.Glyphs[0].Quad.XMax, 1e-3f);

			s.Horizontal = HorizontalAlign.Right;
			Run("a", s);
			Assert.AreEqual(-0.5f, _sink.Glyphs[0].Quad.XMin, 1e-3f);
			Assert.AreEqual(0f, _sink.Glyphs[0].Quad.XMax, 1e-3f);
		}

		[Test]
		public void VerticalAnchors_ShiftWholeBlock()
		{
			var s = TextLayoutSettings.Default;

			s.Vertical = VerticalAnchor.Top;
			Run("a", s);
			Assert.AreEqual(-0.8f, _sink.Glyphs[0].Quad.YMin, 1e-3f);

			s.Vertical = VerticalAnchor.Middle;
			Run("a", s);
			Assert.AreEqual(-0.3f, _sink.Glyphs[0].Quad.YMin, 1e-3f);

			s.Vertical = VerticalAnchor.Bottom;
			Run("a", s);
			Assert.AreEqual(0.2f, _sink.Glyphs[0].Quad.YMin, 1e-3f);

			s.Vertical = VerticalAnchor.Baseline;
			Run("a", s);
			Assert.AreEqual(0f, _sink.Glyphs[0].Quad.YMin, 1e-3f);
		}

		[Test]
		public void Truncate_DropsLinesBeyondLimit()
		{
			var s = TextLayoutSettings.Default;
			s.MaxLines = 2;
			s.Overflow = OverflowMode.Truncate;

			var r = Run("a\nb\nab", s);

			Assert.IsTrue(r.Truncated);
			Assert.AreEqual(2, r.LineCount);
			Assert.AreEqual(2, r.GlyphCount);
		}

		[Test]
		public void Ellipsis_SplicesLastLineToFit()
		{
			var s = TextLayoutSettings.Default;
			s.MaxLines = 1;
			s.Overflow = OverflowMode.Ellipsis;
			s.MaxLineWidth = 1.0f;

			var r = Run("ab\nab\nab", s);

			Assert.IsTrue(r.Truncated);
			Assert.AreEqual(2, r.GlyphCount); // a + …
			Assert.AreEqual(0x2026, _sink.Glyphs[1].Codepoint);
			Assert.AreEqual(-1, _sink.Glyphs[1].SourceIndex);
			Assert.AreEqual(1.0f, r.TotalWidth, 1e-3f);
		}

		[Test]
		public void MissingGlyph_RaisesEvent_AndFallsBackThroughSpaceAdvance()
		{
			int events = 0;
			int lastCp = 0;
			_layouter.OnMissingGlyph += cp => { events++; lastCp = cp; };

			var r = Run("aXb", TextLayoutSettings.Default);

			Assert.AreEqual(1, events);
			Assert.AreEqual('X', lastCp);
			Assert.AreEqual(2, r.GlyphCount);
			Assert.AreEqual(1.25f, r.TotalWidth, 1e-3f); // a + space + b
		}

		[Test]
		public void SkipPolicy_ContributesNothing_AndIsInvisibleToKerning()
		{
			var s = TextLayoutSettings.Default;
			s.MissingPolicy = MissingGlyphPolicy.Skip;

			var r = Run("aXb", s);

			Assert.AreEqual(1.0f, r.TotalWidth, 1e-3f); // a(.5) + b(.5), no a→b kern
		}

		[Test]
		public void Tab_AdvancesBySpaceMultiples()
		{
			var r = Run("a\tb", TextLayoutSettings.Default);

			Assert.AreEqual(2.0f, r.TotalWidth, 1e-3f);
			Assert.AreEqual(2, r.GlyphCount); // tab invisible
		}
	}
}
