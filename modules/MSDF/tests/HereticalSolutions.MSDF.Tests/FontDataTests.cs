using NUnit.Framework;

namespace HereticalSolutions.MSDF.Tests
{
	[TestFixture]
	public class FontDataTests
	{
		private static MSDFFontBuilder MakeBuilder()
		{
			var builder = new MSDFFontBuilder
			{
				FontName = "TestFont",
				DesignSize = 64f,
				LineHeight = 1.2f,
				Ascender = 0.8f,
				Descender = -0.2f,
				PxRange = 4f
			};
			return builder;
		}

		[Test]
		public void Builder_ToImmutable_PreservesMetrics()
		{
			var font = MakeBuilder().ToImmutable();

			Assert.AreEqual("TestFont", font.FontName);
			Assert.AreEqual(64f, font.DesignSize);
			Assert.AreEqual(1.2f, font.LineHeight);
			Assert.AreEqual(0.8f, font.Ascender);
			Assert.AreEqual(-0.2f, font.Descender);
			Assert.AreEqual(4f, font.PxRange);
		}

		[Test]
		public void Glyph_RoundTrips_ThroughFlatArrays()
		{
			var builder = MakeBuilder();
			builder.AddGlyph(new GlyphEntry(
				'A', 0.6f,
				new GlyphRect(0f, 0f, 0.5f, 0.7f),
				new GlyphRect(0.1f, 0.1f, 0.2f, 0.2f),
				true));
			builder.AddGlyph(new GlyphEntry(' ', 0.25f, GlyphRect.Zero, GlyphRect.Zero, false));

			var font = builder.ToImmutable();
			var roundTripped = MSDFFontData.FromArrays(
				font.FontName, font.DesignSize, font.LineHeight, font.Ascender, font.Descender,
				font.PxRange, font.ToGlyphArray(), null, null);

			Assert.AreEqual(2, roundTripped.GlyphCount);
			Assert.IsTrue(roundTripped.TryGetGlyph('A', out var glyphA));
			Assert.AreEqual(0.6f, glyphA.Advance);
			Assert.IsTrue(glyphA.HasVisuals);
			Assert.IsTrue(roundTripped.TryGetGlyph(' ', out var glyphSpace));
			Assert.IsFalse(glyphSpace.HasVisuals);
			Assert.AreEqual(0, roundTripped.DuplicatesDropped);
		}

		[Test]
		public void AstralCodepoint_Glyph_RoundTrips()
		{
			const int emoji = 0x1F600; // 😀 — beyond the BMP, breaks legacy 16-bit keys
			var builder = MakeBuilder();
			builder.AddGlyph(new GlyphEntry(
				emoji, 1.0f,
				new GlyphRect(0f, 0f, 1f, 1f),
				new GlyphRect(0f, 0f, 0.5f, 0.5f),
				true));

			var font = builder.ToImmutable();
			Assert.IsTrue(font.Supports(emoji));
			Assert.IsTrue(font.TryGetGlyph(emoji, out var glyph));
			Assert.AreEqual(emoji, glyph.Codepoint);
		}

		[Test]
		public void AstralKerningPair_RoundTrips_WithoutCollision()
		{
			// The legacy (a << 16) | b scheme truncates these to identical low-16 keys:
			// 0x1F600 and 0x1F601 would collide after truncation in a composite int key.
			var builder = MakeBuilder();
			builder.AddKerning(0x1F600, 0x1F601, -0.05f);
			builder.AddKerning(0x1F610, 0x1F611, 0.03f); // differs only in bits above 16

			var font = builder.ToImmutable();

			Assert.AreEqual(-0.05f, font.GetKerning(0x1F600, 0x1F601));
			Assert.AreEqual(0.03f, font.GetKerning(0x1F610, 0x1F611));
			Assert.AreEqual(2, font.KerningPairCount);
		}

		[Test]
		public void Kerning_RoundTrips_ThroughFlatArrays()
		{
			var builder = MakeBuilder();
			builder.AddKerning('A', 'V', -0.08f);

			var font = builder.ToImmutable();
			font.ToKerningArrays(out long[] keys, out float[] values);

			var roundTripped = MSDFFontData.FromArrays(
				font.FontName, font.DesignSize, font.LineHeight, font.Ascender, font.Descender,
				font.PxRange, null, keys, values);

			Assert.AreEqual(-0.08f, roundTripped.GetKerning('A', 'V'));
		}

		[Test]
		public void MissingGlyph_AndKerning_ReturnDefaults()
		{
			var font = MakeBuilder().ToImmutable();

			Assert.IsFalse(font.TryGetGlyph('Q', out _));
			Assert.IsFalse(font.Supports('Q'));
			Assert.AreEqual(0f, font.GetKerning('A', 'B'));
		}

		[Test]
		public void DuplicateGlyph_LastWriteWins_AndIsCounted()
		{
			var builder = MakeBuilder();
			builder.AddGlyph(new GlyphEntry('A', 0.5f, GlyphRect.Zero, GlyphRect.Zero, true));
			builder.AddGlyph(new GlyphEntry('A', 0.7f, GlyphRect.Zero, GlyphRect.Zero, true));

			var font = builder.ToImmutable();

			Assert.AreEqual(1, font.DuplicatesDropped);
			Assert.AreEqual(1, font.GlyphCount);
			Assert.IsTrue(font.TryGetGlyph('A', out var glyph));
			Assert.AreEqual(0.7f, glyph.Advance);
		}

		[Test]
		public void FromArrays_DuplicateCodepoint_IsCounted()
		{
			var glyphs = new[]
			{
				new GlyphEntry('B', 0.5f, GlyphRect.Zero, GlyphRect.Zero, true),
				new GlyphEntry('B', 0.6f, GlyphRect.Zero, GlyphRect.Zero, true)
			};

			var font = MSDFFontData.FromArrays(
				"X", 64f, 1.2f, 0.8f, -0.2f, 4f, glyphs, null, null);

			Assert.AreEqual(1, font.DuplicatesDropped);
			Assert.AreEqual(1, font.GlyphCount);
			Assert.AreEqual(0f, font.GetKerning(0, 0)); // no kerning pairs were provided
			Assert.IsTrue(font.TryGetGlyph('B', out var glyph));
			Assert.AreEqual(0.6f, glyph.Advance);
		}

		[Test]
		public void Builder_MutationAfterToImmutable_DoesNotAffectProducedFont()
		{
			var builder = MakeBuilder();
			builder.AddGlyph(new GlyphEntry('C', 0.5f, GlyphRect.Zero, GlyphRect.Zero, true));
			var font = builder.ToImmutable();

			builder.AddGlyph(new GlyphEntry('D', 0.5f, GlyphRect.Zero, GlyphRect.Zero, true));

			Assert.AreEqual(1, font.GlyphCount);
			Assert.IsFalse(font.Supports('D'));
		}

		[Test]
		public void KerningKey_ComposeDecompose_RoundTrips_AstralValues()
		{
			long key = KerningKey.Compose(0x1F600, 'A');
			KerningKey.Decompose(key, out int first, out int second);

			Assert.AreEqual(0x1F600, first);
			Assert.AreEqual('A', second);
		}
	}
}
