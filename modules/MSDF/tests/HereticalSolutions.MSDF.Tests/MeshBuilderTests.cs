using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace HereticalSolutions.MSDF.Tests
{
	[TestFixture]
	public class MeshBuilderTests
	{
		private struct V
		{
			public float X, Y, U, Vv, R, G, B, A;
		}

		private sealed class ListMeshWriter : ITextMeshWriter
		{
			public readonly List<V> Vertices = new List<V>();
			public readonly List<int> Indices = new List<int>();
			public int BeginCalls;
			public int EndCalls;

			public void Begin(int glyphCapacityHint)
			{
				BeginCalls++;
				Vertices.Clear();
				Indices.Clear();
				if (Vertices.Capacity < glyphCapacityHint * 4)
					Vertices.Capacity = glyphCapacityHint * 4;
			}

			public void WriteGlyph(in GlyphQuad quad, in GlyphColor color, EFontStyle styles, object submeshKey)
			{
				int b = Vertices.Count;
				Vertices.Add(new V { X = quad.XMin, Y = quad.YMin, U = quad.UMin, Vv = quad.VMin, R = color.R, G = color.G, B = color.B, A = color.A });
				Vertices.Add(new V { X = quad.XMax, Y = quad.YMin, U = quad.UMax, Vv = quad.VMin, R = color.R, G = color.G, B = color.B, A = color.A });
				Vertices.Add(new V { X = quad.XMax, Y = quad.YMax, U = quad.UMax, Vv = quad.VMax, R = color.R, G = color.G, B = color.B, A = color.A });
				Vertices.Add(new V { X = quad.XMin, Y = quad.YMax, U = quad.UMin, Vv = quad.VMax, R = color.R, G = color.G, B = color.B, A = color.A });
				Indices.Add(b + 0); Indices.Add(b + 2); Indices.Add(b + 1);
				Indices.Add(b + 0); Indices.Add(b + 3); Indices.Add(b + 2);
			}

			public void End() { EndCalls++; }
		}

		private static PositionedGlyph Glyph(float x0, float y0, float x1, float y1)
		{
			return new PositionedGlyph(0, 'a', new GlyphQuad(x0, y0, x1, y1, 0.1f, 0.1f, 0.2f, 0.2f), 0);
		}

		[Test]
		public void SingleQuad_VertexOrderAndWinding()
		{
			var builder = new TextMeshBuilder();
			var writer = new ListMeshWriter();

			int vcount = builder.Build(
				new List<PositionedGlyph> { Glyph(0f, 0f, 0.5f, 0.7f) },
				GlyphColor.White, writer);

			Assert.AreEqual(4, vcount);
			Assert.AreEqual(6, builder.LastIndexCount);
			Assert.AreEqual(1, writer.BeginCalls);
			Assert.AreEqual(1, writer.EndCalls);

			Assert.AreEqual(0f, writer.Vertices[0].X); Assert.AreEqual(0f, writer.Vertices[0].Y);       // BL
			Assert.AreEqual(0.5f, writer.Vertices[1].X); Assert.AreEqual(0f, writer.Vertices[1].Y);     // BR
			Assert.AreEqual(0.5f, writer.Vertices[2].X); Assert.AreEqual(0.7f, writer.Vertices[2].Y);   // TR
			Assert.AreEqual(0f, writer.Vertices[3].X); Assert.AreEqual(0.7f, writer.Vertices[3].Y);     // TL

			Assert.AreEqual(new[] { 0, 2, 1, 0, 3, 2 }, writer.Indices);
		}

		[Test]
		public void MultiQuad_IndexIntegrity()
		{
			var builder = new TextMeshBuilder();
			var writer = new ListMeshWriter();

			var glyphs = new List<PositionedGlyph>();
			for (int i = 0; i < 100; i++)
				glyphs.Add(Glyph(i, 0, i + 0.5f, 0.7f));

			builder.Build(glyphs, GlyphColor.White, writer);

			Assert.AreEqual(400, writer.Vertices.Count);
			Assert.AreEqual(600, writer.Indices.Count);

			for (int q = 0; q < 100; q++)
			{
				int b = q * 4;
				for (int t = 0; t < 6; t++)
				{
					int ix = writer.Indices[q * 6 + t];
					Assert.GreaterOrEqual(ix, b);
					Assert.LessOrEqual(ix, b + 3);
				}
			}
		}

		[Test]
		public void BigText_NoUshortOverflow()
		{
			var builder = new TextMeshBuilder();
			var writer = new ListMeshWriter();

			var glyphs = new List<PositionedGlyph>(20000);
			for (int i = 0; i < 20000; i++)
				glyphs.Add(Glyph(i * 0.5f, 0, i * 0.5f + 0.4f, 0.7f));

			int vcount = builder.Build(glyphs, GlyphColor.White, writer);

			Assert.AreEqual(80000, vcount);
			Assert.AreEqual(120000, writer.Indices.Count);
			Assert.AreEqual(79996, writer.Indices[119994]); // would wrap under ushort
		}

		[Test]
		public void EmptyAndNull_AreSafe()
		{
			var builder = new TextMeshBuilder();
			var writer = new ListMeshWriter();

			Assert.AreEqual(0, builder.Build(new List<PositionedGlyph>(), GlyphColor.White, writer));
			Assert.AreEqual(0, builder.Build(null, GlyphColor.White, writer));
			Assert.Throws<ArgumentNullException>(() =>
				builder.Build(new List<PositionedGlyph>(), GlyphColor.White, null));
		}

		[Test]
		public void Color_PropagatesToAllVertices()
		{
			var builder = new TextMeshBuilder();
			var writer = new ListMeshWriter();
			var color = new GlyphColor(1f, 0.5f, 0.25f, 1f);

			builder.Build(new List<PositionedGlyph> { Glyph(0, 0, 1, 1) }, in color, writer);

			foreach (var v in writer.Vertices)
				Assert.AreEqual(0.5f, v.G, 1e-6f);
		}
	}
}
