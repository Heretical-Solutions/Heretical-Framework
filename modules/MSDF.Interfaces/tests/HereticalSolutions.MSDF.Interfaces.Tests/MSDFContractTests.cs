using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;

using HereticalSolutions.MSDF;

using NUnit.Framework;

namespace HereticalSolutions.MSDF.Interfaces.Tests
{
	/// <summary>
	/// Pure-contract tests for the MSDF contracts package. The package carries no
	/// implementation, so the surface is pinned by reflection and by the behavior of
	/// the value types, enums, settings defaults, and the static extension helper.
	/// </summary>
	[TestFixture]
	public class MSDFContractTests
	{
		private static readonly Type[] ExpectedInterfaces =
		{
			typeof(IAtlasBaker),
			typeof(IReadOnlyMSDFFont),
			typeof(IFontResolver),
			typeof(IRichTextParser),
			typeof(ISpriteAtlas),
			typeof(ITextGlyphSink),
			typeof(ITextLayouter),
			typeof(ITextMeshBuilder),
			typeof(ITextMeshWriter),
		};

		private static readonly Type[] ExpectedEnums =
		{
			typeof(EFontStyle),
			typeof(HorizontalAlign),
			typeof(MissingGlyphPolicy),
			typeof(OverflowMode),
			typeof(VerticalAnchor),
		};

		private static readonly Type[] ExpectedStructs =
		{
			typeof(GlyphEntry),
			typeof(GlyphRect),
			typeof(GlyphQuad),
			typeof(SpriteEntry),
			typeof(PositionedGlyph),
			typeof(TextLayoutResult),
			typeof(TextLayoutSettings),
			typeof(TextSpan),
			typeof(GlyphColor),
		};

		private static readonly Type[] ExpectedClasses =
		{
			typeof(AtlasBakeReport),
			typeof(AtlasBakeResult),
			typeof(AtlasBakeSettings),
		};

		private static readonly Type[] ExpectedStaticClasses =
		{
			typeof(TextMeshWriterExtensions),
			typeof(MeshBucketKeys),
		};

		[Test]
		public void ContractSurface_ExposesExactlyTheTwentyEightPublicTypesInOneNamespace()
		{
			Type[] exported = typeof(IAtlasBaker).Assembly.GetExportedTypes();

			Assert.AreEqual(28, exported.Length, "The contracts package must expose exactly twenty-eight public types.");
			Assert.IsTrue(
				exported.All(type => type.Namespace == "HereticalSolutions.MSDF"),
				"Every public type must live in the normalized namespace HereticalSolutions.MSDF.");

			foreach (Type expected in ExpectedInterfaces)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsInterface, $"{expected.Name} must be an interface.");
				Assert.IsFalse(actual.IsGenericTypeDefinition, $"{expected.Name} must not be generic.");
			}

			foreach (Type expected in ExpectedEnums)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsEnum, $"{expected.Name} must be an enum.");
			}

			foreach (Type expected in ExpectedStructs)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsValueType && !actual.IsEnum, $"{expected.Name} must be a struct.");
			}

			foreach (Type expected in ExpectedClasses)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsClass && !actual.IsAbstract, $"{expected.Name} must be a plain class.");
			}

			foreach (Type expected in ExpectedStaticClasses)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsAbstract && actual.IsSealed, $"{expected.Name} must be a static class.");
			}
		}

		[Test]
		public void EFontStyle_PreservesSourceFlagValues()
		{
			Assert.AreEqual(0, (int)EFontStyle.None);
			Assert.AreEqual(1, (int)EFontStyle.Bold);
			Assert.AreEqual(2, (int)EFontStyle.Italic);

			CollectionAssert.AreEqual(
				new[] { "None", "Bold", "Italic" },
				Enum.GetNames(typeof(EFontStyle)));

			Assert.IsNotNull(
				typeof(EFontStyle).GetCustomAttribute<FlagsAttribute>(),
				"EFontStyle must keep its [Flags] attribute.");
		}

		[Test]
		public void LayoutEnums_PreserveSourceDeclarationOrder()
		{
			CollectionAssert.AreEqual(
				new[] { "Left", "Center", "Right" },
				Enum.GetNames(typeof(HorizontalAlign)));

			CollectionAssert.AreEqual(
				new[] { "Skip", "ReplacementChar" },
				Enum.GetNames(typeof(MissingGlyphPolicy)));

			CollectionAssert.AreEqual(
				new[] { "Overflow", "Truncate", "Ellipsis" },
				Enum.GetNames(typeof(OverflowMode)));

			CollectionAssert.AreEqual(
				new[] { "Top", "Middle", "Bottom", "Baseline" },
				Enum.GetNames(typeof(VerticalAnchor)));
		}

		[Test]
		public void GlyphRect_PreservesGeometryEqualityAndFormatting()
		{
			GlyphRect rect = new GlyphRect(1f, 2f, 3f, 5.5f);

			Assert.AreEqual(2f, rect.Width);
			Assert.AreEqual(3.5f, rect.Height);
			Assert.AreEqual(0f, GlyphRect.Zero.Width);
			Assert.AreEqual(0f, GlyphRect.Zero.Height);

			GlyphRect same = new GlyphRect(1f, 2f, 3f, 5.5f);
			Assert.IsTrue(rect.Equals(same));
			Assert.IsTrue(rect.Equals((object)same));
			Assert.IsFalse(rect.Equals(new GlyphRect(0f, 0f, 0f, 0f)));
			Assert.AreEqual(rect.GetHashCode(), same.GetHashCode());

			Assert.AreEqual($"[L{1f} B{2f} R{3f} T{5.5f}]", rect.ToString());
		}

		[Test]
		public void GlyphColor_PreservesConstantsAndFormatting()
		{
			Assert.AreEqual(1f, GlyphColor.White.R);
			Assert.AreEqual(1f, GlyphColor.White.G);
			Assert.AreEqual(1f, GlyphColor.White.B);
			Assert.AreEqual(1f, GlyphColor.White.A);
			Assert.AreEqual(0f, GlyphColor.Black.R);
			Assert.AreEqual(1f, GlyphColor.Black.A);

			Assert.AreEqual(
				$"({0.25f:F2},{0.5f:F2},{0.75f:F2},{1f:F2})",
				new GlyphColor(0.25f, 0.5f, 0.75f, 1f).ToString());
		}

		[Test]
		public void GlyphQuadAndGlyphEntry_PreserveConstructorRoundTrips()
		{
			GlyphQuad quad = new GlyphQuad(1f, 2f, 3f, 4f, 0.1f, 0.2f, 0.3f, 0.4f);
			Assert.AreEqual(2f, quad.Width);
			Assert.AreEqual(2f, quad.Height);
			Assert.AreEqual(0.1f, quad.UMin);
			Assert.AreEqual(0.4f, quad.VMax);

			GlyphRect plane = new GlyphRect(0f, 0f, 1f, 1f);
			GlyphRect uv = new GlyphRect(0.5f, 0.5f, 0.75f, 0.75f);
			GlyphEntry entry = new GlyphEntry(65, 0.5f, plane, uv, true);
			Assert.AreEqual(65, entry.Codepoint);
			Assert.AreEqual(0.5f, entry.Advance);
			Assert.AreEqual(plane, entry.PlaneBounds);
			Assert.AreEqual(uv, entry.AtlasUV);
			Assert.IsTrue(entry.HasVisuals);
		}

		[Test]
		public void TextSpan_NormalizesDefaultsAndSpriteDetection()
		{
			TextSpan span = new TextSpan(null);
			Assert.AreEqual(string.Empty, span.Text);
			Assert.IsNull(span.FontOverride);
			Assert.AreEqual(1f, span.SizeScale);
			Assert.AreEqual(GlyphColor.White, span.Color);
			Assert.AreEqual(EFontStyle.None, span.Styles);
			Assert.AreEqual(0f, span.VerticalOffset);
			Assert.IsFalse(span.IsSprite);

			TextSpan sprite = new TextSpan(
				"x", null, -2f, default, EFontStyle.Bold, 0.25f, "smiley");
			Assert.AreEqual(1f, sprite.SizeScale, "A non-positive size scale must normalize to 1.");
			Assert.AreEqual(GlyphColor.White, sprite.Color, "A default color must normalize to White.");
			Assert.AreEqual(EFontStyle.Bold, sprite.Styles);
			Assert.AreEqual(0.25f, sprite.VerticalOffset);
			Assert.IsTrue(sprite.IsSprite);
		}

		[Test]
		public void PositionedGlyph_NormalizesColorAndSpriteDetection()
		{
			GlyphQuad quad = new GlyphQuad(0f, 0f, 1f, 1f, 0f, 0f, 1f, 1f);
			PositionedGlyph glyph = new PositionedGlyph(3, 65, quad, 1);
			Assert.AreEqual(3, glyph.SourceIndex);
			Assert.AreEqual(65, glyph.Codepoint);
			Assert.AreEqual(quad, glyph.Quad);
			Assert.AreEqual(1, glyph.LineIndex);
			Assert.IsNull(glyph.Font);
			Assert.AreEqual(GlyphColor.White, glyph.Color);
			Assert.AreEqual(EFontStyle.None, glyph.Styles);
			Assert.IsNull(glyph.SpriteName);
			Assert.IsFalse(glyph.IsSprite);

			PositionedGlyph sprite = new PositionedGlyph(
				0, 0xE000, quad, 0, null, new GlyphColor(1f, 0f, 0f, 1f), EFontStyle.Italic, "custom");
			Assert.AreEqual(new GlyphColor(1f, 0f, 0f, 1f), sprite.Color);
			Assert.AreEqual(EFontStyle.Italic, sprite.Styles);
			Assert.AreEqual("custom", sprite.SpriteName);
			Assert.IsTrue(sprite.IsSprite);
		}

		[Test]
		public void TextLayoutSettings_DefaultPinsSourceDefaults()
		{
			TextLayoutSettings settings = TextLayoutSettings.Default;

			Assert.AreEqual(float.MaxValue, settings.MaxLineWidth);
			Assert.AreEqual(0, settings.MaxLines);
			Assert.AreEqual(1f, settings.LineSpacing);
			Assert.AreEqual(HorizontalAlign.Left, settings.Horizontal);
			Assert.AreEqual(VerticalAnchor.Baseline, settings.Vertical);
			Assert.AreEqual(OverflowMode.Overflow, settings.Overflow);
			Assert.AreEqual(MissingGlyphPolicy.ReplacementChar, settings.MissingPolicy);
			Assert.AreEqual('?', (char)settings.ReplacementCodepoint);
			Assert.IsTrue(settings.WordWrap);
			Assert.AreEqual(" \t", settings.BreakCharacters);
			Assert.AreEqual(4, settings.TabWidth);
			Assert.IsNull(settings.SpriteAtlas);
		}

		[Test]
		public void BakingContracts_PreserveSignaturesAndCloneBehavior()
		{
			Type baker = typeof(IAtlasBaker);
			Assert.AreEqual(2, DeclaredMethods(baker).Length);

			AssertSignature(
				Method(baker, "GetSupportedCodepoints"),
				typeof(HashSet<uint>),
				typeof(string));

			MethodInfo bake = Method(baker, "Bake");
			AssertSignature(
				bake,
				typeof(AtlasBakeReport),
				typeof(AtlasBakeSettings),
				typeof(AtlasBakeResult).MakeByRefType());
			Assert.IsTrue(bake.GetParameters()[1].IsOut);
			Assert.IsFalse(bake.GetParameters()[1].IsIn);

			AtlasBakeSettings settings = new AtlasBakeSettings
			{
				FontFilePath = "/tmp/font.ttf",
				Codepoints = new uint[] { 65u, 66u },
			};
			AtlasBakeSettings clone = settings.Clone();
			Assert.AreEqual(settings.FontFilePath, clone.FontFilePath);
			Assert.AreEqual(settings.FontSize, clone.FontSize);
			Assert.IsNotNull(clone.Codepoints);
			Assert.AreNotSame(settings.Codepoints, clone.Codepoints, "Clone must deep-copy the codepoint array.");
			CollectionAssert.AreEqual(settings.Codepoints, clone.Codepoints);
			clone.Codepoints[0] = 99u;
			Assert.AreEqual(65u, settings.Codepoints[0], "Mutating the clone must not touch the original.");

			AtlasBakeReport report = new AtlasBakeReport
			{
				Success = false,
				Error = "missing font",
				GlyphsBaked = 0,
				UnsupportedCodepoints = new uint[] { 0x1F600 },
				Duration = TimeSpan.Zero,
			};
			Assert.IsFalse(report.Success);
			Assert.AreEqual("missing font", report.Error);
			Assert.AreEqual(TimeSpan.Zero, report.Duration);

			AtlasBakeResult result = new AtlasBakeResult
			{
				TexturePixels = new byte[16],
				Width = 4,
				Height = 4,
				BakeHash = "abc",
			};
			Assert.IsNull(result.FontData);
			Assert.AreEqual("abc", result.BakeHash);
		}

		[Test]
		public void FontContract_PreservesReadOnlySurface()
		{
			Type font = typeof(IReadOnlyMSDFFont);
			Assert.AreEqual(8, font.GetProperties().Length);
			Assert.AreEqual(5, DeclaredMethods(font).Length);

			Assert.AreSame(typeof(string), font.GetProperty("FontName").PropertyType);
			Assert.AreSame(typeof(float), font.GetProperty("DesignSize").PropertyType);
			Assert.AreSame(typeof(float), font.GetProperty("LineHeight").PropertyType);
			Assert.AreSame(typeof(float), font.GetProperty("Ascender").PropertyType);
			Assert.AreSame(typeof(float), font.GetProperty("Descender").PropertyType);
			Assert.AreSame(typeof(float), font.GetProperty("PxRange").PropertyType);
			Assert.AreSame(typeof(int), font.GetProperty("GlyphCount").PropertyType);
			Assert.AreSame(typeof(int), font.GetProperty("KerningPairCount").PropertyType);

			MethodInfo tryGetGlyph = Method(font, "TryGetGlyph");
			AssertSignature(tryGetGlyph, typeof(bool), typeof(int), typeof(GlyphEntry).MakeByRefType());
			Assert.IsTrue(tryGetGlyph.GetParameters()[1].IsOut);

			AssertSignature(Method(font, "GetKerning"), typeof(float), typeof(int), typeof(int));
			AssertSignature(Method(font, "Supports"), typeof(bool), typeof(int));
			AssertSignature(Method(font, "ToGlyphArray"), typeof(GlyphEntry[]));

			MethodInfo toKerning = Method(font, "ToKerningArrays");
			AssertSignature(
				toKerning,
				typeof(void),
				typeof(long[]).MakeByRefType(),
				typeof(float[]).MakeByRefType());
			Assert.IsTrue(toKerning.GetParameters()[0].IsOut);
			Assert.IsTrue(toKerning.GetParameters()[1].IsOut);
		}

		[Test]
		public void LayoutContracts_PreserveMemberSignatures()
		{
			AssertSignature(
				Method(typeof(IFontResolver), "GetFont"),
				typeof(IReadOnlyMSDFFont),
				typeof(string));
			Assert.AreEqual(1, DeclaredMethods(typeof(IFontResolver)).Length);

			MethodInfo tryParse = Method(typeof(IRichTextParser), "TryParse");
			AssertSignature(
				tryParse,
				typeof(bool),
				typeof(string),
				typeof(IFontResolver),
				typeof(List<TextSpan>).MakeByRefType(),
				typeof(string).MakeByRefType());
			Assert.IsTrue(tryParse.GetParameters()[2].IsOut);
			Assert.IsTrue(tryParse.GetParameters()[3].IsOut);

			Type atlas = typeof(ISpriteAtlas);
			Assert.AreEqual(2, DeclaredMethods(atlas).Length);
			MethodInfo tryGetSprite = Method(atlas, "TryGetSprite");
			AssertSignature(tryGetSprite, typeof(bool), typeof(string), typeof(SpriteEntry).MakeByRefType());
			Assert.IsTrue(tryGetSprite.GetParameters()[1].IsOut);
			MethodInfo byCodepoint = Method(atlas, "TryGetSpriteByCodepoint");
			AssertSignature(byCodepoint, typeof(bool), typeof(int), typeof(SpriteEntry).MakeByRefType());
			Assert.IsTrue(byCodepoint.GetParameters()[1].IsOut);

			Type sink = typeof(ITextGlyphSink);
			Assert.AreEqual(2, DeclaredMethods(sink).Length);
			AssertSignature(Method(sink, "Prepare"), typeof(void), typeof(int));
			MethodInfo write = Method(sink, "Write");
			AssertSignature(write, typeof(void), typeof(PositionedGlyph).MakeByRefType());
			Assert.IsTrue(write.GetParameters()[0].IsIn);
			Assert.IsFalse(write.GetParameters()[0].IsOut);

			Type layouter = typeof(ITextLayouter);
			EventInfo missing = layouter.GetEvent("OnMissingGlyph");
			Assert.IsNotNull(missing, "ITextLayouter must declare the OnMissingGlyph event.");
			Assert.AreSame(typeof(Action<int>), missing.EventHandlerType);

			MethodInfo[] layouts = DeclaredMethods(layouter);
			Assert.AreEqual(2, layouts.Length);
			MethodInfo flat = layouts.Single(method => method.GetParameters()[0].ParameterType == typeof(string));
			AssertSignature(
				flat,
				typeof(TextLayoutResult),
				typeof(string),
				typeof(IReadOnlyMSDFFont),
				typeof(float),
				typeof(TextLayoutSettings).MakeByRefType(),
				typeof(ITextGlyphSink));
			Assert.IsTrue(flat.GetParameters()[3].IsIn);
			MethodInfo spans = layouts.Single(method => method.GetParameters()[0].ParameterType == typeof(IReadOnlyList<TextSpan>));
			AssertSignature(
				spans,
				typeof(TextLayoutResult),
				typeof(IReadOnlyList<TextSpan>),
				typeof(IReadOnlyMSDFFont),
				typeof(float),
				typeof(TextLayoutSettings).MakeByRefType(),
				typeof(ITextGlyphSink));
			Assert.IsTrue(spans.GetParameters()[3].IsIn);
		}

		[Test]
		public void MeshContracts_PreserveSignaturesAndExtensionForwarding()
		{
			Type builder = typeof(ITextMeshBuilder);
			Assert.AreEqual(2, builder.GetProperties().Length);
			Assert.AreSame(typeof(int), builder.GetProperty("LastVertexCount").PropertyType);
			Assert.AreSame(typeof(int), builder.GetProperty("LastIndexCount").PropertyType);

			MethodInfo build = Method(builder, "Build");
			AssertSignature(
				build,
				typeof(int),
				typeof(IReadOnlyList<PositionedGlyph>),
				typeof(GlyphColor).MakeByRefType(),
				typeof(ITextMeshWriter));
			Assert.IsTrue(build.GetParameters()[1].IsIn);

			Type writer = typeof(ITextMeshWriter);
			Assert.AreEqual(3, DeclaredMethods(writer).Length);
			AssertSignature(Method(writer, "Begin"), typeof(void), typeof(int));
			MethodInfo writeGlyph = Method(writer, "WriteGlyph");
			AssertSignature(
				writeGlyph,
				typeof(void),
				typeof(GlyphQuad).MakeByRefType(),
				typeof(GlyphColor).MakeByRefType(),
				typeof(EFontStyle),
				typeof(object));
			Assert.IsTrue(writeGlyph.GetParameters()[0].IsIn);
			Assert.IsTrue(writeGlyph.GetParameters()[1].IsIn);
			AssertSignature(Method(writer, "End"), typeof(void));

			RecordingMeshWriter recording = new RecordingMeshWriter();
			GlyphQuad quad = new GlyphQuad(0f, 0f, 1f, 1f, 0f, 0f, 1f, 1f);
			GlyphColor color = new GlyphColor(1f, 1f, 1f, 1f);
			recording.WriteQuad(quad, color);

			Assert.AreEqual(0, recording.BeginCalls);
			Assert.AreEqual(0, recording.EndCalls);
			Assert.AreEqual(1, recording.WriteCalls);
			Assert.AreEqual(quad, recording.LastQuad);
			Assert.AreEqual(color, recording.LastColor);
			Assert.AreEqual(EFontStyle.None, recording.LastStyles);
			Assert.IsNull(recording.LastSubmeshKey);

			Assert.IsNotNull(MeshBucketKeys.SpriteAtlas);
			Assert.IsNotNull(MeshBucketKeys.BaseFont);
			Assert.AreNotSame(MeshBucketKeys.SpriteAtlas, MeshBucketKeys.BaseFont);
			Assert.AreEqual(2, typeof(MeshBucketKeys).GetFields().Length);
		}

		private sealed class RecordingMeshWriter : ITextMeshWriter
		{
			public int BeginCalls;
			public int EndCalls;
			public int WriteCalls;
			public GlyphQuad LastQuad;
			public GlyphColor LastColor;
			public EFontStyle LastStyles;
			public object LastSubmeshKey;

			public void Begin(int glyphCapacityHint)
			{
				BeginCalls++;
			}

			public void WriteGlyph(in GlyphQuad quad, in GlyphColor color, EFontStyle styles, object submeshKey)
			{
				WriteCalls++;
				LastQuad = quad;
				LastColor = color;
				LastStyles = styles;
				LastSubmeshKey = submeshKey;
			}

			public void End()
			{
				EndCalls++;
			}
		}

		private static MethodInfo Method(Type contract, string name)
		{
			MethodInfo[] matches = DeclaredMethods(contract).Where(method => method.Name == name).ToArray();
			Assert.AreEqual(1, matches.Length, $"{contract.Name}.{name} must be declared exactly once.");
			return matches[0];
		}

		private static MethodInfo[] DeclaredMethods(Type contract)
		{
			return contract.GetMethods()
				.Where(method => !method.IsSpecialName)
				.ToArray();
		}

		private static void AssertSignature(MethodInfo method, Type returnType, params Type[] parameterTypes)
		{
			Assert.IsNotNull(method, "Method must exist.");
			Assert.AreSame(returnType, method.ReturnType, $"{method.Name} return type mismatch.");
			Type[] actual = method.GetParameters().Select(parameter => parameter.ParameterType).ToArray();
			CollectionAssert.AreEqual(parameterTypes, actual, $"{method.Name} parameter mismatch.");
		}
	}
}