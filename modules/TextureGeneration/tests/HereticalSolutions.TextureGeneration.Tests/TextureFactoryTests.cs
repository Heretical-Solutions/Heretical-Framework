using HereticalSolutions.Math;

using NUnit.Framework;

namespace HereticalSolutions.TextureGeneration.Tests
{
	/// <summary>
	/// Facade tests for the TextureFactory: the interface contract and the
	/// byte-for-byte delegation to the primitive generators.
	/// </summary>
	[TestFixture]
	public class TextureFactoryTests
	{
		private static readonly Color32 Black = new Color32(0, 0, 0, 255);

		private static readonly Color32 White = new Color32(255, 255, 255, 255);

		[Test]
		public void FactoryImplementsTheContract()
		{
			Assert.IsInstanceOf<ITextureFactory>(new TextureFactory());
		}

		[Test]
		public void CreateSolidMatchesThePrimitive()
		{
			ITextureFactory factory = new TextureFactory();

			TextureData produced = factory.CreateSolid(new Color32(10, 20, 30, 40));
			TextureData expected = TexturePrimitives.Solid(new Color32(10, 20, 30, 40));

			AssertGeometryMatches(expected, produced);
			CollectionAssert.AreEqual(expected.Pixels, produced.Pixels);
		}

		[Test]
		public void CreateCheckerMatchesThePrimitive()
		{
			ITextureFactory factory = new TextureFactory();

			TextureData produced = factory.CreateChecker(16, 4, Black, White);
			TextureData expected = TexturePrimitives.Checker(16, 4, Black, White);

			AssertGeometryMatches(expected, produced);
			CollectionAssert.AreEqual(expected.Pixels, produced.Pixels);
		}

		[Test]
		public void CreateValueNoiseMatchesThePrimitive()
		{
			ITextureFactory factory = new TextureFactory();

			TextureData produced = factory.CreateValueNoise(16, 42, 8);
			TextureData expected = TexturePrimitives.ValueNoise(16, 42, 8);

			AssertGeometryMatches(expected, produced);
			CollectionAssert.AreEqual(expected.Pixels, produced.Pixels);
		}

		[Test]
		public void CreateLinearGradientMatchesThePrimitive()
		{
			ITextureFactory factory = new TextureFactory();

			TextureData produced = factory.CreateLinearGradient(8, Black, White, vertical: true);
			TextureData expected = TexturePrimitives.LinearGradient(8, Black, White, vertical: true);

			AssertGeometryMatches(expected, produced);
			CollectionAssert.AreEqual(expected.Pixels, produced.Pixels);
		}

		[Test]
		public void CreateRadialGradientMatchesThePrimitive()
		{
			ITextureFactory factory = new TextureFactory();

			TextureData produced = factory.CreateRadialGradient(8, Black, White, 0.5f, 0.5f, 0.4f);
			TextureData expected = TexturePrimitives.RadialGradient(8, Black, White, 0.5f, 0.5f, 0.4f);

			AssertGeometryMatches(expected, produced);
			CollectionAssert.AreEqual(expected.Pixels, produced.Pixels);
		}

		private static void AssertGeometryMatches(TextureData expected, TextureData produced)
		{
			Assert.AreEqual(expected.Width, produced.Width);
			Assert.AreEqual(expected.Height, produced.Height);
			Assert.AreEqual(expected.Channels, produced.Channels);
		}
	}
}