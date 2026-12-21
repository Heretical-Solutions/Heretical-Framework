using NUnit.Framework;

namespace HereticalSolutions.MSDF.Tests
{
	[TestFixture]
	public class CustomEmojiTests
	{
		private sealed class PuaAtlas : ISpriteAtlas
		{
			public bool TryGetSprite(string name, out SpriteEntry entry)
			{
				entry = default;
				return false;
			}

			public bool TryGetSpriteByCodepoint(int codepoint, out SpriteEntry entry)
			{
				if (codepoint == 0xE001)
				{
					entry = new SpriteEntry("peepo", new GlyphRect(0, 0, 0.5f, 1f), 1.5f, 1f, 0f);
					return true;
				}
				entry = default;
				return false;
			}
		}

		[Test]
		public void PuaCodepoint_ResolvesToSprite_NotReplacement()
		{
			var layouter = new TextLayouter();
			var font = new StubFont();
			var sink = new ListGlyphSink();
			var settings = TextLayoutSettings.Default;
			settings.SpriteAtlas = new PuaAtlas();

			var r = layouter.Layout("ab", font, 32f, in settings, sink);

			Assert.AreEqual(3, r.GlyphCount);
			var sprite = sink.Glyphs.Find(g => g.IsSprite);
			Assert.IsTrue(sprite.IsSprite);
			Assert.AreEqual("peepo", sprite.SpriteName);
			Assert.AreEqual(48f, sprite.Quad.Width, 1e-3f); // 1.5em × 32
		}

		[Test]
		public void PuaCodepoint_WithoutAtlas_FallsBackToMissingPolicy()
		{
			var layouter = new TextLayouter();
			var font = new StubFont();
			var sink = new ListGlyphSink();
			var settings = TextLayoutSettings.Default;

			int missing = 0;
			layouter.OnMissingGlyph += _ => missing++;
			layouter.Layout("ab", font, 32f, in settings, sink);

			Assert.AreEqual(1, missing);
		}
	}
}
