using System.Collections.Generic;
using NUnit.Framework;

namespace HereticalSolutions.MSDF.Tests
{
	[TestFixture]
	public class SpriteTests
	{
		private sealed class StubAtlas : ISpriteAtlas
		{
			public bool TryGetSpriteByCodepoint(int codepoint, out SpriteEntry entry)
			{
				entry = default;
				return false;
			}

			public bool TryGetSprite(string name, out SpriteEntry entry)
			{
				if (name == "sword")
				{
					entry = new SpriteEntry("sword", new GlyphRect(0f, 0f, 0.5f, 1f), 2f, 1f, 0f);
					return true;
				}
				entry = default;
				return false;
			}
		}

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

		[Test]
		public void Sprite_LayoutsAsBaselineAlignedPseudoGlyph()
		{
			var spans = new List<TextSpan>
			{
				new TextSpan("a "),
				new TextSpan("", spriteName: "sword"),
				new TextSpan(" b")
			};
			var settings = TextLayoutSettings.Default;
			settings.SpriteAtlas = new StubAtlas();

			var r = _layouter.Layout(spans, _font, 32f, in settings, _sink);

			Assert.AreEqual(3, r.GlyphCount); // a, sword, b
			var sword = _sink.Glyphs.Find(g => g.IsSprite);
			Assert.IsTrue(sword.IsSprite);
			Assert.AreEqual("sword", sword.SpriteName);
			Assert.AreEqual(0.75f, sword.Quad.XMin, 1e-3f);
			Assert.AreEqual(64f, sword.Quad.Width, 1e-3f);  // 2em × 32
			Assert.AreEqual(32f, sword.Quad.Height, 1e-3f); // 1em × 32
		}

		[Test]
		public void UnknownSprite_RaisesMissingGlyphEvent()
		{
			var spans = new List<TextSpan> { new TextSpan("", spriteName: "nosuch") };
			var settings = TextLayoutSettings.Default;
			settings.SpriteAtlas = new StubAtlas();

			int events = 0;
			_layouter.OnMissingGlyph += _ => events++;
			_layouter.Layout(spans, _font, 32f, in settings, _sink);

			Assert.AreEqual(1, events);
		}
	}
}
