using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using MsdfAtlasGen;
using Msdfgen;
using Msdfgen.Extensions;

namespace HereticalSolutions.MSDF.Baking.MsdfSharp
{
	/// <summary>
	/// Engine-independent MSDF atlas baker implementing <see cref="IAtlasBaker"/>: it bakes a
	/// font file plus a resolved charset into an RGBA8 multi-channel signed-distance-field atlas
	/// and immutable runtime font data (<see cref="IReadOnlyMSDFFont"/>). The pipeline loads the
	/// font through FreeType, loads glyph geometry, packs glyph boxes into a square atlas
	/// (auto-fitting from <see cref="AtlasBakeSettings.InitialAtlasSize"/> by doubling the side
	/// until the charset packs, capped at <see cref="AtlasBakeSettings.MaxAtlasSize"/>), applies
	/// deterministic edge coloring, generates per-glyph MSDF distance fields, converts the float
	/// atlas to RGBA8 pixels (alpha forced to opaque), and extracts font metrics, glyph entries,
	/// and a capped set of kerning pairs into an <see cref="MSDFFontBuilder"/>.
	/// <para>
	/// User-facing failures — a missing or unreadable font file, a font FreeType rejects,
	/// invalid settings, a charset the font cannot supply, a packing failure within the atlas
	/// cap, or cancellation — return an <see cref="AtlasBakeReport"/> with
	/// <see cref="AtlasBakeReport.Success"/> false and a descriptive
	/// <see cref="AtlasBakeReport.Error"/>; <see cref="Bake"/> never throws for those cases
	/// (and leaves the <c>result</c> out-parameter null). A null <c>settings</c> argument is a
	/// programming error at the call site and throws <see cref="ArgumentNullException"/>.
	/// </para>
	/// <para>
	/// Cancellation is honored at pipeline stage boundaries and inside the glyph and kerning
	/// loops; the atlas generation stage itself runs to completion once started (the underlying
	/// generator accepts no token), so cancellation takes effect before generation begins and at
	/// every later stage. Progress reporting maps the pipeline onto <see cref="AtlasBakeSettings.Progress"/>
	/// over 0..1 and reaches 1.0 on a successful bake.
	/// </para>
	/// <para>
	/// Knobs the baking contract does not expose are fixed at the values the upstream baking
	/// pipeline defaults to: miter limit 1.0, overlapping-contour support enabled, automatic
	/// distance error correction with distance checks at edges, no scanline pass, zero inner
	/// pixel padding, no vertical flip of the generated atlas, and the font name taken from the
	/// font file name without extension. The pixel layout is row-major RGBA8 in the generator's
	/// own row order; consumers apply any orientation their texture path expects.
	/// </para>
	/// </summary>
	public sealed class MsdfSharpAtlasBaker : IAtlasBaker
	{
		private const float ProgressFontLoaded = 0.05f;
		private const float ProgressCharsetLoaded = 0.10f;
		private const float ProgressPacked = 0.25f;
		private const float ProgressEdgeColoringSpan = 0.05f;
		private const float ProgressGenerated = 0.90f;
		private const float ProgressKerned = 0.95f;
		private const float ProgressComplete = 1.0f;

		/// <summary>
		/// Enumerates every codepoint the font file's character maps expose. The enumeration is
		/// raw: control codepoints and reserved ranges are not filtered; filter with
		/// <see cref="CharsetPresets.IsAllowed"/> when building a charset from the result.
		/// Returns an empty set when the path is empty, the file cannot be read, FreeType
		/// rejects the font, or the FreeType native library is unavailable; this method never
		/// throws.
		/// </summary>
		/// <param name="fontFilePath">Absolute or relative path to the font file.</param>
		/// <returns>The set of supported codepoints, or an empty set when the font cannot be read.</returns>
		public HashSet<uint> GetSupportedCodepoints(string fontFilePath)
		{
			var supported = new HashSet<uint>();
			if (string.IsNullOrWhiteSpace(fontFilePath))
				return supported;
			if (!File.Exists(fontFilePath))
				return supported;

			byte[] fontBytes;
			try
			{
				fontBytes = File.ReadAllBytes(fontFilePath);
			}
			catch (IOException)
			{
				return supported;
			}
			catch (UnauthorizedAccessException)
			{
				return supported;
			}

			FreetypeHandle library = null;
			FontHandle font = null;
			try
			{
				library = FreetypeHandle.Initialize();
				if (library == null)
					return supported;
				font = FontHandle.LoadFontData(library, fontBytes);
				if (font == null)
					return supported;
				if (FontLoader.GetAvailableCodepoints(out List<uint> codepoints, font))
				{
					foreach (uint codepoint in codepoints)
						supported.Add(codepoint);
				}
			}
			catch (DllNotFoundException)
			{
				return supported;
			}
			catch (EntryPointNotFoundException)
			{
				return supported;
			}
			catch (TypeInitializationException)
			{
				return supported;
			}
			finally
			{
				font?.Dispose();
				library?.Dispose();
			}
			return supported;
		}

		/// <summary>
		/// Bakes <paramref name="settings"/> into an MSDF atlas and immutable font data. On
		/// success the report carries the baked-glyph count, the resolved atlas dimensions, the
		/// glyph-box coverage (sum of placed glyph box areas divided by total atlas texels), the
		/// kerning pair count and the number of pairs dropped by the per-glyph cap, the requested
		/// codepoints the font does not support, and the elapsed duration; the result carries the
		/// RGBA8 pixels, the atlas dimensions, the immutable font data, and the bake hash.
		/// User-facing failures return a failed report and never throw; see the type remarks.
		/// </summary>
		/// <param name="settings">The bake settings. Must not be null (throws
		/// <see cref="ArgumentNullException"/>).</param>
		/// <param name="result">The bake result on success; null on every failure path.</param>
		/// <returns>The bake report.</returns>
		public AtlasBakeReport Bake(AtlasBakeSettings settings, out AtlasBakeResult result)
		{
			if (settings == null)
				throw new ArgumentNullException(nameof(settings));

			result = null;
			var stopwatch = Stopwatch.StartNew();
			var report = new AtlasBakeReport
			{
				UnsupportedCodepoints = Array.Empty<uint>()
			};

			if (string.IsNullOrWhiteSpace(settings.FontFilePath))
				return Fail(report, stopwatch, "FontFilePath is required.");
			if (settings.FontSize <= 0)
				return Fail(report, stopwatch, "FontSize must be positive (got " + settings.FontSize.ToString(CultureInfo.InvariantCulture) + ").");
			if (settings.PxRange <= 0f)
				return Fail(report, stopwatch, "PxRange must be positive (got " + settings.PxRange.ToString(CultureInfo.InvariantCulture) + ").");
			if (settings.InitialAtlasSize <= 0)
				return Fail(report, stopwatch, "InitialAtlasSize must be positive (got " + settings.InitialAtlasSize.ToString(CultureInfo.InvariantCulture) + ").");
			if (settings.MaxAtlasSize <= 0)
				return Fail(report, stopwatch, "MaxAtlasSize must be positive (got " + settings.MaxAtlasSize.ToString(CultureInfo.InvariantCulture) + ").");
			if (settings.MaxAtlasSize < settings.InitialAtlasSize)
				return Fail(report, stopwatch, "MaxAtlasSize (" + settings.MaxAtlasSize.ToString(CultureInfo.InvariantCulture) + ") must be at least InitialAtlasSize (" + settings.InitialAtlasSize.ToString(CultureInfo.InvariantCulture) + ").");
			if (settings.Codepoints == null || settings.Codepoints.Length == 0)
				return Fail(report, stopwatch, "At least one codepoint is required; resolve the charset with CharsetPresets or GetSupportedCodepoints.");
			if (settings.MaxKerningPairsPerGlyph < 0)
				return Fail(report, stopwatch, "MaxKerningPairsPerGlyph must not be negative (got " + settings.MaxKerningPairsPerGlyph.ToString(CultureInfo.InvariantCulture) + ").");
			if (settings.Cancellation.IsCancellationRequested)
				return Fail(report, stopwatch, "Bake cancelled.");
			if (!File.Exists(settings.FontFilePath))
				return Fail(report, stopwatch, "Font file not found: '" + settings.FontFilePath + "'.");

			byte[] fontBytes;
			try
			{
				fontBytes = File.ReadAllBytes(settings.FontFilePath);
			}
			catch (IOException ex)
			{
				return Fail(report, stopwatch, "Could not read the font file: " + ex.Message);
			}
			catch (UnauthorizedAccessException ex)
			{
				return Fail(report, stopwatch, "Could not read the font file: " + ex.Message);
			}

			FreetypeHandle library = null;
			FontHandle font = null;
			try
			{
				library = FreetypeHandle.Initialize();
				if (library == null)
					return Fail(report, stopwatch, "FreeType could not initialise.");
				font = FontHandle.LoadFontData(library, fontBytes);
				if (font == null)
					return Fail(report, stopwatch, "FreeType could not load the font file (unsupported or corrupt font).");
			}
			catch (DllNotFoundException)
			{
				return Fail(report, stopwatch, NativeLoadError);
			}
			catch (EntryPointNotFoundException)
			{
				return Fail(report, stopwatch, NativeLoadError);
			}
			catch (TypeInitializationException)
			{
				return Fail(report, stopwatch, NativeLoadError);
			}

			try
			{
				var output = RunPipeline(settings, font, report, stopwatch);
				if (output.Result != null)
					result = output.Result;
				return output.Report;
			}
			finally
			{
				font.Dispose();
				library.Dispose();
			}
		}

		private const string NativeLoadError =
			"The FreeType native library could not be loaded; install libfreetype or ensure the FreeTypeSharp runtimes assets are available.";

		private sealed class BakeOutput
		{
			public AtlasBakeReport Report;
			public AtlasBakeResult Result;
		}

		private static AtlasBakeReport Fail(AtlasBakeReport report, Stopwatch stopwatch, string error)
		{
			report.Error = error;
			report.Duration = stopwatch.Elapsed;
			return report;
		}

		private static void ReportProgress(System.IProgress<float> progress, float value)
		{
			progress?.Report(value);
		}

		private BakeOutput RunPipeline(AtlasBakeSettings settings, FontHandle font, AtlasBakeReport report, Stopwatch stopwatch)
		{
			var charset = new Charset();
			foreach (uint codepoint in settings.Codepoints)
				charset.Add(codepoint);

			var geometry = new FontGeometry();
			int loaded = geometry.LoadCharset(font, settings.FontSize, charset, true, false);
			if (loaded < 0)
				return new BakeOutput { Report = Fail(report, stopwatch, "Font metrics could not be loaded from the font file.") };

			var unsupported = new List<uint>();
			foreach (uint codepoint in charset)
			{
				if (geometry.GetGlyph(codepoint) == null)
					unsupported.Add(codepoint);
			}
			report.UnsupportedCodepoints = unsupported.ToArray();

			if (loaded == 0)
				return new BakeOutput { Report = Fail(report, stopwatch, "No glyphs could be loaded for the requested charset.") };
			geometry.SetName(Path.GetFileNameWithoutExtension(settings.FontFilePath));

			ReportProgress(settings.Progress, ProgressFontLoaded);
			ReportProgress(settings.Progress, ProgressCharsetLoaded);

			if (settings.Cancellation.IsCancellationRequested)
				return new BakeOutput { Report = Fail(report, stopwatch, "Bake cancelled.") };

			var glyphs = geometry.GetGlyphs().Glyphs.ToArray();
			var packer = new TightAtlasPacker();
			packer.SetPixelRange(new Msdfgen.Range(settings.PxRange));
			packer.SetMiterLimit(1.0);
			packer.SetSpacing(settings.Spacing);
			packer.SetInnerPixelPadding(new Padding(0));
			packer.SetOuterPixelPadding(new Padding(settings.OuterPadding));

			bool packed = false;
			long side = settings.InitialAtlasSize;
			while (side <= settings.MaxAtlasSize)
			{
				if (settings.Cancellation.IsCancellationRequested)
					return new BakeOutput { Report = Fail(report, stopwatch, "Bake cancelled.") };
				packer.SetDimensions((int)side, (int)side);
				if (packer.Pack(glyphs) == 0)
				{
					packed = true;
					break;
				}
				side *= 2;
			}
			if (!packed)
			{
				return new BakeOutput
				{
					Report = Fail(report, stopwatch,
						"Packing failed: glyphs do not fit within MaxAtlasSize (" + settings.MaxAtlasSize.ToString(CultureInfo.InvariantCulture) +
						"). Reduce the sample point size or distance range, or shrink the charset.")
				};
			}

			packer.GetDimensions(out int atlasWidth, out int atlasHeight);
			report.AtlasWidth = atlasWidth;
			report.AtlasHeight = atlasHeight;
			float packScale = (float)packer.GetScale();
			ReportProgress(settings.Progress, ProgressPacked);

			for (int i = 0; i < glyphs.Length; i++)
			{
				if (settings.Cancellation.IsCancellationRequested)
					return new BakeOutput { Report = Fail(report, stopwatch, "Bake cancelled.") };
				Shape shape = glyphs[i].GetShape();
				if (shape != null)
					EdgeColoring.EdgeColoringSimple(shape, settings.AngleThreshold, settings.EdgeColoringSeed);
				ReportProgress(settings.Progress,
					ProgressPacked + ProgressEdgeColoringSpan * (i + 1) / glyphs.Length);
			}

			var config = new MSDFGeneratorConfig(
				true,
				new ErrorCorrectionConfig(
					ErrorCorrectionConfig.DistanceErrorCorrectionMode.AUTO,
					ErrorCorrectionConfig.DistanceCheckMode.CHECK_DISTANCE_AT_EDGE));
			var generator = new ImmediateAtlasGenerator<float>(atlasWidth, atlasHeight, GenerateGlyph, 3);
			generator.SetAttributes(new GeneratorAttributes { Config = config, ScanlinePass = false });
			generator.SetThreadCount(Math.Max(1, Environment.ProcessorCount - 1));
			generator.Generate(glyphs, new GenerationProgress(settings.Progress, ProgressPacked + ProgressEdgeColoringSpan, ProgressGenerated - ProgressPacked - ProgressEdgeColoringSpan));

			if (settings.Cancellation.IsCancellationRequested)
				return new BakeOutput { Report = Fail(report, stopwatch, "Bake cancelled.") };

			var atlasBitmap = generator.AtlasStorage.Bitmap;
			int width = atlasBitmap.Width;
			int height = atlasBitmap.Height;
			int channels = atlasBitmap.Channels;
			float[] sourcePixels = atlasBitmap.Pixels;
			var texturePixels = new byte[width * height * 4];
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					int sourceIndex = (y * width + x) * channels;
					int targetIndex = (y * width + x) * 4;
					byte red = ToByte(sourcePixels[sourceIndex]);
					texturePixels[targetIndex] = red;
					texturePixels[targetIndex + 1] = channels > 1 ? ToByte(sourcePixels[sourceIndex + 1]) : red;
					texturePixels[targetIndex + 2] = channels > 2 ? ToByte(sourcePixels[sourceIndex + 2]) : red;
					texturePixels[targetIndex + 3] = channels > 3 ? ToByte(sourcePixels[sourceIndex + 3]) : (byte)255;
				}
			}

			var metrics = geometry.GetMetrics();
			float em = (float)metrics.EmSize;
			if (em <= 0f)
				em = settings.FontSize;
			float postEm = em * packScale;
			if (postEm <= 0f)
				postEm = em;

			var builder = new MSDFFontBuilder
			{
				FontName = geometry.GetName(),
				DesignSize = settings.FontSize,
				LineHeight = (float)(metrics.LineHeight / em),
				Ascender = (float)(metrics.AscenderY / em),
				Descender = (float)(metrics.DescenderY / em),
				PxRange = settings.PxRange
			};

			int glyphsBaked = 0;
			long usedTexels = 0;
			for (int i = 0; i < glyphs.Length; i++)
			{
				GlyphGeometry glyph = glyphs[i];
				glyph.GetQuadPlaneBounds(out double planeL, out double planeB, out double planeR, out double planeT);
				glyph.GetQuadAtlasBounds(out double atlasL, out double atlasB, out double atlasR, out double atlasT);
				bool hasVisuals = !glyph.IsWhitespace();
				builder.AddGlyph(new GlyphEntry(
					glyph.GetCodepoint(),
					(float)(glyph.GetAdvance() / em),
					new GlyphRect(
						(float)(planeL / postEm),
						(float)(planeB / postEm),
						(float)(planeR / postEm),
						(float)(planeT / postEm)),
					ToAtlasUV(atlasL, atlasB, atlasR, atlasT, atlasWidth, atlasHeight),
					hasVisuals));
				if (hasVisuals)
				{
					glyph.GetBoxSize(out int boxWidth, out int boxHeight);
					if (boxWidth > 0 && boxHeight > 0)
					{
						glyphsBaked++;
						usedTexels += (long)boxWidth * boxHeight;
					}
				}
			}

			int kerningCap = settings.MaxKerningPairsPerGlyph;
			int kerningPairsCapped = 0;
			if (kerningCap > 0)
			{
				double geometryScale = geometry.GetGeometryScale();
				for (int i = 0; i < glyphs.Length; i++)
				{
					if (settings.Cancellation.IsCancellationRequested)
						return new BakeOutput { Report = Fail(report, stopwatch, "Bake cancelled.") };
					GlyphGeometry first = glyphs[i];
					int firstCodepoint = first.GetCodepoint();
					if (firstCodepoint == 0)
						continue;
					var pairs = new List<(int Codepoint, double Value)>();
					for (int j = 0; j < glyphs.Length; j++)
					{
						GlyphGeometry second = glyphs[j];
						int secondCodepoint = second.GetCodepoint();
						if (secondCodepoint == 0)
							continue;
						if (FontLoader.GetKerning(
								out double kerning,
								font,
								new GlyphIndex((uint)first.GetIndex()),
								new GlyphIndex((uint)second.GetIndex()),
								FontCoordinateScaling.None) && kerning != 0)
						{
							pairs.Add((secondCodepoint, geometryScale * kerning));
						}
					}
					if (pairs.Count > kerningCap)
					{
						kerningPairsCapped += pairs.Count - kerningCap;
						pairs = pairs.OrderByDescending(pair => Math.Abs(pair.Value)).Take(kerningCap).ToList();
					}
					foreach (var pair in pairs)
						builder.AddKerning(firstCodepoint, pair.Codepoint, (float)(pair.Value / em));
				}
			}

			report.GlyphsBaked = glyphsBaked;
			report.KerningPairCount = builder.KerningPairCount;
			report.KerningPairsCapped = kerningPairsCapped;
			long totalTexels = (long)atlasWidth * atlasHeight;
			report.Coverage = totalTexels > 0 ? (float)((double)usedTexels / totalTexels) : 0f;
			report.Duration = stopwatch.Elapsed;
			report.Success = true;

			var result = new AtlasBakeResult
			{
				TexturePixels = texturePixels,
				Width = atlasWidth,
				Height = atlasHeight,
				FontData = builder.ToImmutable(),
				BakeHash = BakeHash.Compute(settings.FontFilePath, settings.Codepoints, settings)
			};

			ReportProgress(settings.Progress, ProgressKerned);
			ReportProgress(settings.Progress, ProgressComplete);

			return new BakeOutput { Report = report, Result = result };
		}

		private static void GenerateGlyph(Bitmap<float> bitmap, GlyphGeometry glyph, GeneratorAttributes attributes)
		{
			MsdfGenerator.GenerateMSDF(
				bitmap,
				glyph.GetShape(),
				glyph.GetBoxProjection(),
				glyph.GetBoxRange(),
				attributes.Config);
		}

		private static GlyphRect ToAtlasUV(double left, double bottom, double right, double top, int width, int height)
		{
			if (width <= 0 || height <= 0)
				return GlyphRect.Zero;
			return new GlyphRect(
				(float)(left / width),
				(float)(bottom / height),
				(float)(right / width),
				(float)(top / height));
		}

		private static byte ToByte(float value)
		{
			return (byte)Math.Min(255, Math.Max(0, value * 255.0f + 0.5f));
		}

		private sealed class GenerationProgress : System.IProgress<GeneratorProgress>
		{
			private readonly System.IProgress<float> _target;
			private readonly float _start;
			private readonly float _span;
			private readonly object _gate = new object();

			public GenerationProgress(System.IProgress<float> target, float start, float span)
			{
				_target = target;
				_start = start;
				_span = span;
			}

			public void Report(GeneratorProgress value)
			{
				if (_target == null)
					return;
				float mapped = _start + _span * (float)value.Proportion;
				lock (_gate)
				{
					_target.Report(mapped);
				}
			}
		}
	}
}