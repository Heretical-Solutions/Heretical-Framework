using System;

namespace HereticalSolutions.TextureGeneration
{
	/// <summary>
	/// Engine-agnostic texture interchange: width, height, channel count, and a
	/// row-major byte pixel buffer. The single currency of the Texture
	/// generation module — all generators produce it, and engine adapters
	/// (e.g. a rendering backend) consume it without any engine types in the
	/// pipeline.
	/// </summary>
	public class TextureData
	{
		/// <summary>Texture width in pixels.</summary>
		public int Width;

		/// <summary>Texture height in pixels.</summary>
		public int Height;

		/// <summary>Bytes per pixel: 1 = grayscale, 2 = grayscale + alpha, 3 = RGB, 4 = RGBA.</summary>
		public int Channels;

		/// <summary>Row-major pixel buffer; Width * Height * Channels bytes, top row first.</summary>
		public byte[] Pixels;

		/// <summary>
		/// Creates a texture with the given geometry. A null pixel buffer is
		/// allocated zero-filled; a supplied buffer must hold exactly
		/// Width * Height * Channels bytes.
		/// </summary>
		/// <param name="width">Texture width in pixels; must be positive.</param>
		/// <param name="height">Texture height in pixels; must be positive.</param>
		/// <param name="channels">Bytes per pixel; must be between 1 and 4.</param>
		/// <param name="pixels">Optional row-major pixel buffer; allocated zero-filled when null.</param>
		public TextureData(int width, int height, int channels, byte[] pixels = null)
		{
			if (width <= 0 || height <= 0)
				throw new ArgumentException("Texture dimensions must be positive.");

			if (channels < 1 || channels > 4)
				throw new ArgumentException("Texture channel count must be between 1 and 4.");

			Width = width;
			Height = height;
			Channels = channels;

			Pixels = pixels ?? new byte[width * height * channels];

			if (Pixels.Length != width * height * channels)
				throw new ArgumentException("Pixel buffer length must equal width * height * channels.");
		}

		/// <summary>Total pixel count (Width * Height).</summary>
		public int PixelCount => Width * Height;

		/// <summary>Total byte count (Width * Height * Channels).</summary>
		public int ByteCount => Width * Height * Channels;

		/// <summary>
		/// Writes one pixel's channel bytes into the buffer. The color array
		/// must hold exactly one byte per channel.
		/// </summary>
		/// <param name="x">Pixel column; must be inside the texture.</param>
		/// <param name="y">Pixel row; must be inside the texture.</param>
		/// <param name="color">Channel bytes, one per <see cref="Channels"/>.</param>
		public void SetPixel(int x, int y, byte[] color)
		{
			if (x < 0 || x >= Width || y < 0 || y >= Height)
				throw new ArgumentOutOfRangeException(nameof(x), "Pixel coordinates must be inside the texture.");

			if (color == null || color.Length != Channels)
				throw new ArgumentException("Color must provide exactly one byte per channel.");

			Buffer.BlockCopy(color, 0, Pixels, (y * Width + x) * Channels, Channels);
		}

		/// <summary>
		/// Reads one pixel's channel bytes as a fresh array.
		/// </summary>
		/// <param name="x">Pixel column; must be inside the texture.</param>
		/// <param name="y">Pixel row; must be inside the texture.</param>
		/// <returns>A copy of the pixel's channel bytes.</returns>
		public byte[] GetPixel(int x, int y)
		{
			if (x < 0 || x >= Width || y < 0 || y >= Height)
				throw new ArgumentOutOfRangeException(nameof(x), "Pixel coordinates must be inside the texture.");

			byte[] color = new byte[Channels];

			Buffer.BlockCopy(Pixels, (y * Width + x) * Channels, color, 0, Channels);

			return color;
		}
	}
}