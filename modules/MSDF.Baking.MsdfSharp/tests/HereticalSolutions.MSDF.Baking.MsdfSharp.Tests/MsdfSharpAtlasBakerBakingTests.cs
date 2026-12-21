using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using HereticalSolutions.MSDF;
using HereticalSolutions.MSDF.Baking.MsdfSharp;
using NUnit.Framework;

namespace HereticalSolutions.MSDF.Baking.MsdfSharp.Tests
{
	/// <summary>
	/// End-to-end baking tests for <see cref="MsdfSharpAtlasBaker"/> against a real font file.
	/// The fixture locates a system font (override with the <c>MSDF_BAKING_TEST_FONT</c>
	/// environment variable); when no font is available the tests report as ignored rather than
	/// failed, so the suite stays green on font-less hosts while exercising the full pipeline
	/// (FreeType native loading, packing, edge coloring, MSDF generation, pixel extraction,
	/// font-data extraction, kerning caps, determinism) wherever a font exists.
	/// </summary>
	[TestFixture]
	public class MsdfSharpAtlasBakerBakingTests
	{
		private const uint UnassignedCodepoint = 0x10FFFF;

		private MsdfSharpAtlasBaker _baker;
		private string _fontPath;

		[SetUp]
		public void SetUp()
		{
			_baker = new MsdfSharpAtlasBaker();
			_fontPath = FindTestFont();
			Assume.That(_fontPath, Is.Not.Null, "No system font available for baking tests; set MSDF_BAKING_TEST_FONT to override.");
		}

		private static string FindTestFont()
		{
			string fromEnvironment = Environment.GetEnvironmentVariable("MSDF_BAKING_TEST_FONT");
			if (!string.IsNullOrEmpty(fromEnvironment) && File.Exists(fromEnvironment))
				return fromEnvironment;

			string[] candidates =
			{
				"/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
				"/usr/share/fonts/TTF/DejaVuSans.ttf",
				"/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
				"C:\\Windows\\Fonts\\arial.ttf",
				"/System/Library/Fonts/Supplemental/Arial.ttf",
			};
			foreach (string candidate in candidates)
			{
				if (File.Exists(candidate))
					return candidate;
			}
			return null;
		}

		private static AtlasBakeSettings Settings(string fontPath, uint[] codepoints, int maxKerningPairsPerGlyph = 64)
		{
			return new AtlasBakeSettings
			{
				FontFilePath = fontPath,
				FontSize = 32,
				MaxAtlasSize = 2048,
				InitialAtlasSize = 256,
				PxRange = 4f,
				Spacing = 1,
				OuterPadding = 1,
				Codepoints = codepoints,
				MaxKerningPairsPerGlyph = maxKerningPairsPerGlyph,
				AngleThreshold = 3.0,
				EdgeColoringSeed = 6180339887498948480UL
			};
		}

		[Test]
		public void Bake_AsciiCharset_Succeeds()
		{
			uint[] ascii = CharsetPresets.Ascii();
			var settings = Settings(_fontPath, ascii);
			var report = _baker.Bake(settings, out AtlasBakeResult result);

			Assert.IsTrue(report.Success, report.Error);
			Assert.IsNull(report.Error);
			Assert.IsNotNull(result);
			Assert.IsNotNull(result.TexturePixels);
			Assert.AreEqual(result.Width * result.Height * 4, result.TexturePixels.Length);
			Assert.Greater(report.GlyphsBaked, 80);
			Assert.Greater(report.Coverage, 0f);
			Assert.LessOrEqual(report.Coverage, 1f);
			Assert.Greater(report.Duration, TimeSpan.Zero);
			Assert.IsNotNull(result.FontData);
			Assert.Greater(result.FontData.GlyphCount, 90);
			Assert.IsTrue(result.FontData.Supports('A'));
			Assert.IsTrue(result.FontData.Supports('z'));
			Assert.NotNull(result.BakeHash);
			Assert.True(Regex.IsMatch(result.BakeHash, "^[0-9a-f]{64}$"));
		}

		[Test]
		public void Bake_AutoFit_ProducesBoundedSquareAtlas()
		{
			var settings = Settings(_fontPath, CharsetPresets.Ascii());
			var report = _baker.Bake(settings, out AtlasBakeResult result);

			Assert.IsTrue(report.Success, report.Error);
			Assert.AreEqual(report.AtlasWidth, report.AtlasHeight);
			Assert.GreaterOrEqual(report.AtlasWidth, settings.InitialAtlasSize);
			Assert.LessOrEqual(report.AtlasWidth, settings.MaxAtlasSize);
			Assert.AreEqual(result.Width, report.AtlasWidth);
			Assert.AreEqual(result.Height, report.AtlasHeight);
		}

		[Test]
		public void Bake_Pixels_AreOpaqueRgba()
		{
			var settings = Settings(_fontPath, CharsetPresets.Ascii());
			_baker.Bake(settings, out AtlasBakeResult result);

			Assert.IsNotNull(result);
			int pixelCount = result.TexturePixels.Length / 4;
			int opaqueAlphas = 0;
			for (int i = 3; i < result.TexturePixels.Length; i += 4)
			{
				if (result.TexturePixels[i] == 255)
					opaqueAlphas++;
			}
			Assert.AreEqual(pixelCount, opaqueAlphas);
		}

		[Test]
		public void Bake_SameSettings_ProducesIdenticalHashAndPixels()
		{
			uint[] ascii = CharsetPresets.Ascii();
			var first = _baker.Bake(Settings(_fontPath, ascii), out AtlasBakeResult firstResult);
			var second = _baker.Bake(Settings(_fontPath, ascii), out AtlasBakeResult secondResult);

			Assert.IsTrue(first.Success, first.Error);
			Assert.IsTrue(second.Success, second.Error);
			Assert.AreEqual(firstResult.BakeHash, secondResult.BakeHash);
			Assert.AreEqual(firstResult.TexturePixels, secondResult.TexturePixels);
		}

		[Test]
		public void Bake_UnsupportedCodepoint_IsReported()
		{
			List<uint> charset = new List<uint>(CharsetPresets.Ascii());
			charset.Add(UnassignedCodepoint);
			var settings = Settings(_fontPath, charset.ToArray());
			var report = _baker.Bake(settings, out AtlasBakeResult result);

			Assert.IsTrue(report.Success, report.Error);
			Assert.Contains(UnassignedCodepoint, report.UnsupportedCodepoints);
			Assert.IsFalse(result.FontData.Supports((int)UnassignedCodepoint));
		}

		[Test]
		public void Bake_OnlyUnsupportedCodepoints_FailsAndListsThem()
		{
			var settings = Settings(_fontPath, new[] { UnassignedCodepoint });
			var report = _baker.Bake(settings, out AtlasBakeResult result);

			Assert.IsFalse(report.Success);
			Assert.IsNotNull(report.Error);
			Assert.IsNull(result);
			Assert.Contains(UnassignedCodepoint, report.UnsupportedCodepoints);
		}

		[Test]
		public void Bake_KerningCapZero_ProducesNoKerning()
		{
			var settings = Settings(_fontPath, CharsetPresets.Ascii(), maxKerningPairsPerGlyph: 0);
			var report = _baker.Bake(settings, out AtlasBakeResult result);

			Assert.IsTrue(report.Success, report.Error);
			Assert.AreEqual(0, result.FontData.KerningPairCount);
			Assert.AreEqual(0, report.KerningPairCount);
			Assert.AreEqual(0, report.KerningPairsCapped);
		}

		[Test]
		public void Bake_KerningCapOne_BoundsPairsPerGlyph()
		{
			var settings = Settings(_fontPath, CharsetPresets.Ascii(), maxKerningPairsPerGlyph: 1);
			var report = _baker.Bake(settings, out AtlasBakeResult result);

			Assert.IsTrue(report.Success, report.Error);
			Assert.LessOrEqual(result.FontData.KerningPairCount, result.FontData.GlyphCount);
			Assert.LessOrEqual(report.KerningPairCount, result.FontData.GlyphCount);
			Assert.GreaterOrEqual(report.KerningPairsCapped, 0);
		}

		[Test]
		public void GetSupportedCodepoints_ContainsAsciiRange()
		{
			HashSet<uint> supported = _baker.GetSupportedCodepoints(_fontPath);

			Assert.GreaterOrEqual(supported.Count, 95);
			foreach (uint codepoint in CharsetPresets.Ascii())
			{
				Assert.That(supported, Does.Contain(codepoint));
			}
		}

		[Test]
		public void Bake_Progress_StaysInRangeAndCompletes()
		{
			var values = new List<float>();
			var settings = Settings(_fontPath, CharsetPresets.Ascii());
			settings.Progress = new CollectingProgress(values);
			var report = _baker.Bake(settings, out _);

			Assert.IsTrue(report.Success, report.Error);
			Assert.IsNotEmpty(values);
			foreach (float value in values)
			{
				Assert.GreaterOrEqual(value, 0f);
				Assert.LessOrEqual(value, 1f);
			}
			Assert.AreEqual(1f, values[values.Count - 1]);
		}

		[Test]
		public void Bake_GlyphEntries_AreWellFormed()
		{
			var settings = Settings(_fontPath, CharsetPresets.Ascii());
			_baker.Bake(settings, out AtlasBakeResult result);

			Assert.IsTrue(result.FontData.TryGetGlyph('A', out GlyphEntry letterA));
			Assert.Greater(letterA.Advance, 0f);
			Assert.Greater(letterA.PlaneBounds.Width, 0f);
			Assert.Greater(letterA.PlaneBounds.Height, 0f);
			Assert.GreaterOrEqual(letterA.AtlasUV.Left, 0f);
			Assert.LessOrEqual(letterA.AtlasUV.Right, 1f);
			Assert.GreaterOrEqual(letterA.AtlasUV.Bottom, 0f);
			Assert.LessOrEqual(letterA.AtlasUV.Top, 1f);
			Assert.IsTrue(letterA.HasVisuals);

			Assert.IsTrue(result.FontData.TryGetGlyph(' ', out GlyphEntry space));
			Assert.IsFalse(space.HasVisuals);
			Assert.Greater(space.Advance, 0f);
		}

		[Test]
		public void Bake_FontMetrics_AreSane()
		{
			var settings = Settings(_fontPath, CharsetPresets.Ascii());
			_baker.Bake(settings, out AtlasBakeResult result);

			IReadOnlyMSDFFont font = result.FontData;
			Assert.Greater(font.Ascender, 0f);
			Assert.Less(font.Descender, 0f);
			Assert.Greater(font.LineHeight, 0f);
			Assert.AreEqual((float)settings.FontSize, font.DesignSize);
			Assert.AreEqual(settings.PxRange, font.PxRange);
			Assert.IsNotEmpty(font.FontName);
		}

		private sealed class CollectingProgress : IProgress<float>
		{
			private readonly List<float> _values;

			public CollectingProgress(List<float> values)
			{
				_values = values;
			}

			public void Report(float value)
			{
				lock (_values)
				{
					_values.Add(value);
				}
			}
		}
	}
}
