using NUnit.Framework;

namespace HereticalSolutions.MSDF.Tests
{
	[TestFixture]
	public class RichTextTests
	{
		private sealed class TestFontResolver : IFontResolver
		{
			private readonly StubFont _bold = new StubFont();
			public IReadOnlyMSDFFont GetFont(string name) => name == "boldfont" ? _bold : null;
		}

		private RichTextParser _parser;

		[SetUp]
		public void SetUp() => _parser = new RichTextParser();

		[Test]
		public void PlainText_SingleSpan()
		{
			Assert.IsTrue(_parser.TryParse("plain", null, out var spans, out _));
			Assert.AreEqual(1, spans.Count);
			Assert.AreEqual("plain", spans[0].Text);
		}

		[Test]
		public void Color_AppliesAndRestores()
		{
			_parser.TryParse("a <color=#ff0000>red</color> b", null, out var spans, out _);
			Assert.AreEqual(3, spans.Count);
			Assert.AreEqual("red", spans[1].Text);
			Assert.AreEqual(1f, spans[1].Color.R, 1e-5f);
			Assert.AreEqual(0f, spans[1].Color.G, 1e-5f);
			Assert.AreEqual(GlyphColor.White, spans[2].Color);
		}

		[Test]
		public void BoldItalic_FlagsAndNest()
		{
			_parser.TryParse("<b>bold</b> <i>ital</i>", null, out var spans, out _);
			Assert.AreEqual(EFontStyle.Bold, spans[0].Styles);
			Assert.AreEqual(EFontStyle.Italic, spans[2].Styles);

			_parser.TryParse("<b><i>both</i></b>", null, out var nested, out _);
			Assert.AreEqual(EFontStyle.Bold | EFontStyle.Italic, nested[0].Styles);
		}

		[Test]
		public void Size_PercentRelativeAbsolute()
		{
			_parser.TryParse("<size=200%>x</size>", null, out var s1, out _);
			Assert.AreEqual(2f, s1[0].SizeScale, 1e-5f);
			_parser.TryParse("<size=+0.5>x</size>", null, out var s2, out _);
			Assert.AreEqual(1.5f, s2[0].SizeScale, 1e-5f);
			_parser.TryParse("<size=3>x</size>", null, out var s3, out _);
			Assert.AreEqual(3f, s3[0].SizeScale, 1e-5f);
		}

		[Test]
		public void Font_ResolvesAndUnknownIsLiteral()
		{
			_parser.TryParse("<font=boldfont>x</font>", new TestFontResolver(), out var spans, out _);
			Assert.IsNotNull(spans[0].FontOverride);
			_parser.TryParse("<font=nosuch>x</font>", new TestFontResolver(), out var s2, out _);
			Assert.IsTrue(s2[0].Text.Contains("<font=nosuch>"));
		}

		[Test]
		public void Sprite_ProducesSpriteSpan()
		{
			_parser.TryParse("attack <sprite=sword> now", null, out var spans, out _);
			Assert.AreEqual(3, spans.Count);
			Assert.IsTrue(spans[1].IsSprite);
			Assert.AreEqual("sword", spans[1].SpriteName);
		}

		[Test]
		public void MalformedTags_AreLiteral_AndNeverThrow()
		{
			_parser.TryParse("<color>x</color>", null, out var s1, out _);
			Assert.IsTrue(s1[0].Text.Contains("<color>"));
			_parser.TryParse("<unknown>x</unknown>", null, out var s2, out _);
			Assert.IsTrue(s2[0].Text.Contains("<unknown>"));
			_parser.TryParse("unterminated <color=#fff", null, out var s3, out _);
			Assert.IsTrue(s3[0].Text.Contains("<color=#fff"));
			_parser.TryParse("100[[% sure", null, out var s4, out _);
			Assert.IsTrue(s4[0].Text.Contains("100[%"));
			_parser.TryParse("", null, out var s5, out _);
			Assert.AreEqual(0, s5.Count);
		}
	}
}
