using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using HereticalSolutions.MSDF;
using HereticalSolutions.MSDF.Baking.MsdfSharp;
using NUnit.Framework;

namespace HereticalSolutions.MSDF.Baking.MsdfSharp.Tests
{
	/// <summary>
	/// Validation and failure-path tests for <see cref="MsdfSharpAtlasBaker"/>. These exercise
	/// the contract guarantees (failed reports with descriptive errors, null result, no throws
	/// for user-facing failures) without requiring a font file or the FreeType native library.
	/// </summary>
	[TestFixture]
	public class MsdfSharpAtlasBakerTests
	{
		private MsdfSharpAtlasBaker _baker;

		[SetUp]
		public void SetUp()
		{
			_baker = new MsdfSharpAtlasBaker();
		}

		private static AtlasBakeSettings ValidSettings(string fontFilePath)
		{
			return new AtlasBakeSettings
			{
				FontFilePath = fontFilePath,
				FontSize = 32,
				MaxAtlasSize = 2048,
				InitialAtlasSize = 256,
				PxRange = 4f,
				Spacing = 1,
				OuterPadding = 1,
				Codepoints = CharsetPresets.Ascii(),
				MaxKerningPairsPerGlyph = 8
			};
		}

		[Test]
		public void Bake_NullSettings_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => _baker.Bake(null, out _));
		}

		[Test]
		public void Bake_MissingFontFile_ReturnsFailedReport()
		{
			var settings = ValidSettings(Path.Combine(Path.GetTempPath(), "definitely-missing-" + Guid.NewGuid() + ".ttf"));
			var report = _baker.Bake(settings, out AtlasBakeResult result);

			Assert.IsFalse(report.Success);
			Assert.IsNotNull(report.Error);
			Assert.That(report.Error, Does.Contain("Font file not found"));
			Assert.IsNull(result);
			Assert.AreEqual(0, report.GlyphsBaked);
			Assert.AreEqual(0, report.AtlasWidth);
			Assert.IsEmpty(report.UnsupportedCodepoints);
			Assert.GreaterOrEqual(report.Duration, TimeSpan.Zero);
		}

		[Test]
		public void Bake_EmptyFontPath_ReturnsFailedReport()
		{
			var settings = ValidSettings(string.Empty);
			var report = _baker.Bake(settings, out AtlasBakeResult result);

			Assert.IsFalse(report.Success);
			Assert.IsNotNull(report.Error);
			Assert.IsNull(result);
		}

		[Test]
		public void Bake_NonPositiveFontSize_ReturnsFailedReport()
		{
			var settings = ValidSettings("/nonexistent/font.ttf");
			settings.FontSize = 0;
			var report = _baker.Bake(settings, out _);

			Assert.IsFalse(report.Success);
			Assert.That(report.Error, Does.Contain("FontSize"));
		}

		[Test]
		public void Bake_NonPositivePxRange_ReturnsFailedReport()
		{
			var settings = ValidSettings("/nonexistent/font.ttf");
			settings.PxRange = 0f;
			var report = _baker.Bake(settings, out _);

			Assert.IsFalse(report.Success);
			Assert.That(report.Error, Does.Contain("PxRange"));
		}

		[Test]
		public void Bake_NonPositiveInitialAtlasSize_ReturnsFailedReport()
		{
			var settings = ValidSettings("/nonexistent/font.ttf");
			settings.InitialAtlasSize = 0;
			var report = _baker.Bake(settings, out _);

			Assert.IsFalse(report.Success);
			Assert.That(report.Error, Does.Contain("InitialAtlasSize"));
		}

		[Test]
		public void Bake_NonPositiveMaxAtlasSize_ReturnsFailedReport()
		{
			var settings = ValidSettings("/nonexistent/font.ttf");
			settings.MaxAtlasSize = 0;
			var report = _baker.Bake(settings, out _);

			Assert.IsFalse(report.Success);
			Assert.That(report.Error, Does.Contain("MaxAtlasSize"));
		}

		[Test]
		public void Bake_MaxAtlasBelowInitial_ReturnsFailedReport()
		{
			var settings = ValidSettings("/nonexistent/font.ttf");
			settings.InitialAtlasSize = 512;
			settings.MaxAtlasSize = 256;
			var report = _baker.Bake(settings, out _);

			Assert.IsFalse(report.Success);
			Assert.That(report.Error, Does.Contain("MaxAtlasSize"));
		}

		[Test]
		public void Bake_EmptyCodepoints_ReturnsFailedReport()
		{
			var settings = ValidSettings("/nonexistent/font.ttf");
			settings.Codepoints = Array.Empty<uint>();
			var report = _baker.Bake(settings, out _);

			Assert.IsFalse(report.Success);
			Assert.That(report.Error, Does.Contain("codepoint"));
		}

		[Test]
		public void Bake_NullCodepoints_ReturnsFailedReport()
		{
			var settings = ValidSettings("/nonexistent/font.ttf");
			settings.Codepoints = null;
			var report = _baker.Bake(settings, out _);

			Assert.IsFalse(report.Success);
			Assert.That(report.Error, Does.Contain("codepoint"));
		}

		[Test]
		public void Bake_NegativeKerningCap_ReturnsFailedReport()
		{
			var settings = ValidSettings("/nonexistent/font.ttf");
			settings.MaxKerningPairsPerGlyph = -1;
			var report = _baker.Bake(settings, out _);

			Assert.IsFalse(report.Success);
			Assert.That(report.Error, Does.Contain("MaxKerningPairsPerGlyph"));
		}

		[Test]
		public void Bake_PreCancelledToken_ReturnsCancelledReport()
		{
			using var cts = new CancellationTokenSource();
			cts.Cancel();
			var settings = ValidSettings("/nonexistent/font.ttf");
			settings.Cancellation = cts.Token;
			var report = _baker.Bake(settings, out AtlasBakeResult result);

			Assert.IsFalse(report.Success);
			Assert.That(report.Error, Does.Contain("cancelled"));
			Assert.IsNull(result);
		}

		[Test]
		public void Bake_CorruptFontFile_ReturnsFailedReport()
		{
			string path = Path.GetTempFileName();
			try
			{
				File.WriteAllBytes(path, new byte[] { 0x00, 0x01, 0x02, 0x03, 0xDE, 0xAD, 0xBE, 0xEF });
				var settings = ValidSettings(path);
				var report = _baker.Bake(settings, out AtlasBakeResult result);

				Assert.IsFalse(report.Success);
				Assert.IsNotNull(report.Error);
				Assert.IsNotEmpty(report.Error);
				Assert.IsNull(result);
			}
			finally
			{
				File.Delete(path);
			}
		}

		[Test]
		public void GetSupportedCodepoints_MissingFile_ReturnsEmpty()
		{
			HashSet<uint> supported = _baker.GetSupportedCodepoints(
				Path.Combine(Path.GetTempPath(), "definitely-missing-" + Guid.NewGuid() + ".ttf"));

			Assert.IsNotNull(supported);
			Assert.IsEmpty(supported);
		}

		[Test]
		public void GetSupportedCodepoints_EmptyPath_ReturnsEmpty()
		{
			Assert.IsEmpty(_baker.GetSupportedCodepoints(string.Empty));
			Assert.IsEmpty(_baker.GetSupportedCodepoints(null));
		}

		[Test]
		public void GetSupportedCodepoints_CorruptFile_ReturnsEmpty()
		{
			string path = Path.GetTempFileName();
			try
			{
				File.WriteAllBytes(path, new byte[] { 0xFF, 0xEE, 0xDD, 0xCC });
				Assert.IsEmpty(_baker.GetSupportedCodepoints(path));
			}
			finally
			{
				File.Delete(path);
			}
		}
	}
}