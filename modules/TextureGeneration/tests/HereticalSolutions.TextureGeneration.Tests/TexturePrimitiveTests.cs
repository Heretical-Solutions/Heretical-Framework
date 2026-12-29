using System;
using System.Collections.Generic;

using HereticalSolutions.Math;

using NUnit.Framework;

namespace HereticalSolutions.TextureGeneration.Tests
{
	/// <summary>
	/// Pattern tests for the procedural primitives: checker alternation,
	/// gradient endpoints, solid uniformity, and deterministic in-range value
	/// noise.
	/// </summary>
	[TestFixture]
	public class TexturePrimitiveTests
	{
		private static readonly Color32 Black = new Color32(0, 0, 0, 255);

		private static readonly Color32 White = new Color32(255, 255, 255, 255);

		[Test]
		public void SolidProducesOneByOneRgba()
		{
			TextureData texture = TexturePrimitives.Solid(new Color32(10, 20, 30, 40));

			Assert.AreEqual(1, texture.Width);
			Assert.AreEqual(1, texture.Height);
			Assert.AreEqual(4, texture.Channels);
			CollectionAssert.AreEqual(new byte[] { 10, 20, 30, 40 }, texture.Pixels);
		}

		[Test]
		public void CheckerAlternatesCells()
		{
			const int Size = 8;
			const int Cells = 4;

			TextureData texture = TexturePrimitives.Checker(Size, Cells, Black, White);

			Assert.AreEqual(Size, texture.Width);
			Assert.AreEqual(Size, texture.Height);
			Assert.AreEqual(4, texture.Channels);

			int cellSize = Size / Cells;

			for (int cellY = 0; cellY < Cells; cellY++)
			{
				for (int cellX = 0; cellX < Cells; cellX++)
				{
					bool even = (cellX + cellY) % 2 == 0;

					byte[] pixel = texture.GetPixel(cellX * cellSize, cellY * cellSize);

					CollectionAssert.AreEqual(
						even ? new byte[] { 0, 0, 0, 255 } : new byte[] { 255, 255, 255, 255 },
						pixel);
				}
			}
		}

		[Test]
		public void CheckerClampsCellSizeToOne()
		{
			const int Size = 4;

			TextureData texture = TexturePrimitives.Checker(Size, 8, Black, White);

			for (int y = 0; y < Size; y++)
			{
				for (int x = 0; x < Size; x++)
				{
					byte expected = (x + y) % 2 == 0 ? (byte)0 : (byte)255;

					Assert.AreEqual(expected, texture.Pixels[(y * Size + x) * 4]);
				}
			}
		}

		[Test]
		public void CheckerRejectsInvalidArguments()
		{
			Assert.Throws<ArgumentException>(() => TexturePrimitives.Checker(0, 4, Black, White));
			Assert.Throws<ArgumentException>(() => TexturePrimitives.Checker(8, 0, Black, White));
			Assert.Throws<ArgumentException>(() => TexturePrimitives.Checker(8, -1, Black, White));
		}

		[Test]
		public void CheckerIsDeterministic()
		{
			TextureData first = TexturePrimitives.Checker(16, 4, Black, White);
			TextureData second = TexturePrimitives.Checker(16, 4, Black, White);

			CollectionAssert.AreEqual(first.Pixels, second.Pixels);
		}

		[Test]
		public void ValueNoiseIsDeterministicForTheSameSeed()
		{
			TextureData first = TexturePrimitives.ValueNoise(16, 42, 8);
			TextureData second = TexturePrimitives.ValueNoise(16, 42, 8);

			CollectionAssert.AreEqual(first.Pixels, second.Pixels);
		}

		[Test]
		public void ValueNoiseDiffersForDifferentSeeds()
		{
			TextureData first = TexturePrimitives.ValueNoise(16, 13, 8);
			TextureData second = TexturePrimitives.ValueNoise(16, 47, 8);

			CollectionAssert.AreNotEqual(first.Pixels, second.Pixels);
		}

		[Test]
		public void ValueNoiseVariesAndIsGrayscaleOpaque()
		{
			TextureData texture = TexturePrimitives.ValueNoise(16, 42, 8);

			Assert.AreEqual(16, texture.Width);
			Assert.AreEqual(16, texture.Height);
			Assert.AreEqual(4, texture.Channels);

			var grays = new HashSet<byte>();

			for (int i = 0; i < texture.PixelCount; i++)
			{
				int offset = i * 4;

				Assert.AreEqual(texture.Pixels[offset], texture.Pixels[offset + 1]);
				Assert.AreEqual(texture.Pixels[offset], texture.Pixels[offset + 2]);
				Assert.AreEqual(255, texture.Pixels[offset + 3]);

				grays.Add(texture.Pixels[offset]);
			}

			Assert.Greater(grays.Count, 1);
		}

		[Test]
		public void ValueNoiseRejectsInvalidArguments()
		{
			Assert.Throws<ArgumentException>(() => TexturePrimitives.ValueNoise(0, 42, 8));
			Assert.Throws<ArgumentException>(() => TexturePrimitives.ValueNoise(16, 42, 0));
		}

		[Test]
		public void LinearGradientEndpointsAreExactAndMonotonic()
		{
			const int Size = 8;

			TextureData texture = TexturePrimitives.LinearGradient(Size, Black, White);

			Assert.AreEqual(Size, texture.Width);
			Assert.AreEqual(Size, texture.Height);
			Assert.AreEqual(4, texture.Channels);

			for (int y = 0; y < Size; y++)
			{
				CollectionAssert.AreEqual(
					new byte[] { 0, 0, 0, 255 },
					texture.GetPixel(0, y));

				CollectionAssert.AreEqual(
					new byte[] { 255, 255, 255, 255 },
					texture.GetPixel(Size - 1, y));

				int previous = -1;

				for (int x = 0; x < Size; x++)
				{
					int red = texture.Pixels[(y * Size + x) * 4];

					Assert.GreaterOrEqual(red, previous);

					previous = red;
				}
			}
		}

		[Test]
		public void LinearGradientVerticalRunsTopToBottom()
		{
			const int Size = 8;

			TextureData texture = TexturePrimitives.LinearGradient(Size, Black, White, vertical: true);

			CollectionAssert.AreEqual(
				new byte[] { 0, 0, 0, 255 },
				texture.GetPixel(0, 0));

			CollectionAssert.AreEqual(
				new byte[] { 255, 255, 255, 255 },
				texture.GetPixel(0, Size - 1));

			CollectionAssert.AreEqual(
				texture.GetPixel(0, 0),
				texture.GetPixel(Size - 1, 0));
		}

		[Test]
		public void LinearGradientSinglePixelIsStart()
		{
			TextureData texture = TexturePrimitives.LinearGradient(1, Black, White);

			CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 255 }, texture.Pixels);
		}

		[Test]
		public void LinearGradientRejectsInvalidSize()
		{
			Assert.Throws<ArgumentException>(() => TexturePrimitives.LinearGradient(0, Black, White));
		}

		[Test]
		public void RadialGradientCenterIsStart()
		{
			const int Size = 5;

			TextureData texture = TexturePrimitives.RadialGradient(Size, Black, White);

			CollectionAssert.AreEqual(
				new byte[] { 0, 0, 0, 255 },
				texture.GetPixel(Size / 2, Size / 2));
		}

		[Test]
		public void RadialGradientCornersAreEnd()
		{
			const int Size = 5;

			TextureData texture = TexturePrimitives.RadialGradient(Size, Black, White);

			byte[] end = new byte[] { 255, 255, 255, 255 };

			CollectionAssert.AreEqual(end, texture.GetPixel(0, 0));
			CollectionAssert.AreEqual(end, texture.GetPixel(Size - 1, 0));
			CollectionAssert.AreEqual(end, texture.GetPixel(0, Size - 1));
			CollectionAssert.AreEqual(end, texture.GetPixel(Size - 1, Size - 1));
		}

		[Test]
		public void RadialGradientIsSymmetric()
		{
			const int Size = 5;

			TextureData texture = TexturePrimitives.RadialGradient(Size, Black, White);

			CollectionAssert.AreEqual(
				texture.GetPixel(1, 2),
				texture.GetPixel(Size - 2, 2));

			CollectionAssert.AreEqual(
				texture.GetPixel(2, 1),
				texture.GetPixel(2, Size - 2));
		}

		[Test]
		public void RadialGradientRejectsInvalidArguments()
		{
			Assert.Throws<ArgumentException>(() => TexturePrimitives.RadialGradient(0, Black, White));
			Assert.Throws<ArgumentException>(() => TexturePrimitives.RadialGradient(5, Black, White, radius: 0f));
			Assert.Throws<ArgumentException>(() => TexturePrimitives.RadialGradient(5, Black, White, radius: -0.5f));
		}
	}
}