using System;

using NUnit.Framework;

namespace HereticalSolutions.TextureGeneration.Tests
{
	/// <summary>
	/// Contract tests for the TextureData interchange: geometry validation,
	/// channel-count validation, buffer sizing, and pixel access.
	/// </summary>
	[TestFixture]
	public class TextureDataTests
	{
		[Test]
		public void ConstructorStoresGeometry()
		{
			TextureData texture = new TextureData(8, 4, 3);

			Assert.AreEqual(8, texture.Width);
			Assert.AreEqual(4, texture.Height);
			Assert.AreEqual(3, texture.Channels);
			Assert.AreEqual(32, texture.PixelCount);
			Assert.AreEqual(96, texture.ByteCount);
			Assert.AreEqual(96, texture.Pixels.Length);
		}

		[Test]
		public void NullBufferAllocatesZeroFilled()
		{
			TextureData texture = new TextureData(2, 2, 4);

			Assert.AreEqual(16, texture.Pixels.Length);

			foreach (byte value in texture.Pixels)
			{
				Assert.AreEqual(0, value);
			}
		}

		[Test]
		public void NonPositiveDimensionsThrow()
		{
			Assert.Throws<ArgumentException>(() => new TextureData(0, 4, 4));
			Assert.Throws<ArgumentException>(() => new TextureData(4, 0, 4));
			Assert.Throws<ArgumentException>(() => new TextureData(-1, 4, 4));
		}

		[Test]
		public void InvalidChannelCountThrows()
		{
			Assert.Throws<ArgumentException>(() => new TextureData(4, 4, 0));
			Assert.Throws<ArgumentException>(() => new TextureData(4, 4, 5));
		}

		[Test]
		public void MismatchedBufferThrows()
		{
			Assert.Throws<ArgumentException>(() => new TextureData(2, 2, 4, new byte[10]));
		}

		[Test]
		public void SuppliedBufferIsKept()
		{
			byte[] buffer = new byte[8];
			buffer[0] = 7;

			TextureData texture = new TextureData(2, 2, 2, buffer);

			Assert.AreSame(buffer, texture.Pixels);
			Assert.AreEqual(7, texture.Pixels[0]);
		}

		[Test]
		public void SetPixelGetPixelRoundTrip()
		{
			TextureData texture = new TextureData(4, 4, 4);

			texture.SetPixel(1, 2, new byte[] { 10, 20, 30, 40 });

			byte[] pixel = texture.GetPixel(1, 2);

			CollectionAssert.AreEqual(new byte[] { 10, 20, 30, 40 }, pixel);
			Assert.AreEqual(10, texture.Pixels[(2 * 4 + 1) * 4]);
			Assert.AreEqual(40, texture.Pixels[(2 * 4 + 1) * 4 + 3]);
		}

		[Test]
		public void SetPixelRejectsOutOfBoundsCoordinates()
		{
			TextureData texture = new TextureData(4, 4, 4);

			Assert.Throws<ArgumentOutOfRangeException>(() => texture.SetPixel(-1, 0, new byte[4]));
			Assert.Throws<ArgumentOutOfRangeException>(() => texture.SetPixel(4, 0, new byte[4]));
			Assert.Throws<ArgumentOutOfRangeException>(() => texture.SetPixel(0, -1, new byte[4]));
			Assert.Throws<ArgumentOutOfRangeException>(() => texture.SetPixel(0, 4, new byte[4]));
		}

		[Test]
		public void SetPixelRejectsWrongColorLength()
		{
			TextureData texture = new TextureData(4, 4, 4);

			Assert.Throws<ArgumentException>(() => texture.SetPixel(0, 0, new byte[3]));
			Assert.Throws<ArgumentException>(() => texture.SetPixel(0, 0, null));
		}

		[Test]
		public void GetPixelRejectsOutOfBoundsCoordinates()
		{
			TextureData texture = new TextureData(4, 4, 4);

			Assert.Throws<ArgumentOutOfRangeException>(() => texture.GetPixel(-1, 0));
			Assert.Throws<ArgumentOutOfRangeException>(() => texture.GetPixel(0, 4));
		}
	}
}