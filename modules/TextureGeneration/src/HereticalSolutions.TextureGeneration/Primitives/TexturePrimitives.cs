using System;

using HereticalSolutions.Math;

namespace HereticalSolutions.TextureGeneration
{
	/// <summary>
	/// The procedural texture primitives: solid color, checkerboard, seeded
	/// value noise, and linear/radial gradients. Every generator produces a
	/// 4-channel RGBA <see cref="TextureData"/>; TextureData itself supports
	/// 1-4 channels for custom data. All generators are deterministic: the
	/// same parameters always produce identical pixels.
	/// </summary>
	public static class TexturePrimitives
	{
		#region Solid

		/// <summary>Creates a 1x1 solid-color RGBA texture.</summary>
		/// <param name="color">The pixel color.</param>
		public static TextureData Solid(Color32 color)
		{
			var texture = new TextureData(1, 1, 4);

			byte[] pixel = new byte[4];

			SetFromColor(pixel, color);

			texture.SetPixel(0, 0, pixel);

			return texture;
		}

		#endregion

		#region Checker

		/// <summary>
		/// Creates a square checkerboard RGBA texture. Cell size is
		/// max(1, size / cells); a cell is color A when the sum of its column
		/// and row indices is even, color B otherwise.
		/// </summary>
		/// <param name="size">Texture side length in pixels; must be positive.</param>
		/// <param name="cells">Checker cells per side; must be at least 1.</param>
		/// <param name="colorA">Color of even-parity cells.</param>
		/// <param name="colorB">Color of odd-parity cells.</param>
		public static TextureData Checker(int size, int cells, Color32 colorA, Color32 colorB)
		{
			if (size <= 0)
				throw new ArgumentException("Checker size must be positive.", nameof(size));

			if (cells < 1)
				throw new ArgumentException("Checker cell count must be at least 1.", nameof(cells));

			var texture = new TextureData(size, size, 4);

			int cellSize = System.Math.Max(1, size / cells);

			byte[] pixel = new byte[4];

			for (int y = 0; y < size; y++)
			{
				for (int x = 0; x < size; x++)
				{
					bool even = ((x / cellSize) + (y / cellSize)) % 2 == 0;

					SetFromColor(pixel, even ? colorA : colorB);

					texture.SetPixel(x, y, pixel);
				}
			}

			return texture;
		}

		#endregion

		#region ValueNoise

		/// <summary>
		/// Creates a square seeded value-noise RGBA texture: a deterministic
		/// integer-hash lattice interpolated with smoothstep, written as
		/// grayscale in RGB with opaque alpha. The same size, seed, and cell
		/// count always produce identical pixels.
		/// </summary>
		/// <param name="size">Texture side length in pixels; must be positive.</param>
		/// <param name="seed">Deterministic noise seed.</param>
		/// <param name="cells">Lattice cells across the texture; must be at least 1.</param>
		public static TextureData ValueNoise(int size, int seed, int cells = 8)
		{
			if (size <= 0)
				throw new ArgumentException("Noise size must be positive.", nameof(size));

			if (cells < 1)
				throw new ArgumentException("Noise cell count must be at least 1.", nameof(cells));

			var texture = new TextureData(size, size, 4);

			float cellSize = (float)size / cells;

			byte[] pixel = new byte[4];

			for (int y = 0; y < size; y++)
			{
				for (int x = 0; x < size; x++)
				{
					float fx = x / cellSize;
					float fy = y / cellSize;

					int x0 = (int)fx;
					int y0 = (int)fy;

					float tx = SmoothStep(fx - x0);
					float ty = SmoothStep(fy - y0);

					float v00 = LatticeValue(x0, y0, seed);
					float v10 = LatticeValue(x0 + 1, y0, seed);
					float v01 = LatticeValue(x0, y0 + 1, seed);
					float v11 = LatticeValue(x0 + 1, y0 + 1, seed);

					float top = v00 + (v10 - v00) * tx;
					float bottom = v01 + (v11 - v01) * tx;
					float value = top + (bottom - top) * ty;

					byte gray = (byte)(value * 255f);

					pixel[0] = gray;
					pixel[1] = gray;
					pixel[2] = gray;
					pixel[3] = 255;

					texture.SetPixel(x, y, pixel);
				}
			}

			return texture;
		}

		private static float SmoothStep(float t)
		{
			return t * t * (3f - 2f * t);
		}

		private static float LatticeValue(int x, int y, int seed)
		{
			unchecked
			{
				uint combined = (uint)x * 374761393u
					+ (uint)y * 668265263u
					+ (uint)seed * 1274126177u;

				return FinalizeHash(combined) / (float)uint.MaxValue;
			}
		}

		private static uint FinalizeHash(uint value)
		{
			value ^= value >> 16;
			value *= 0x85ebca6bu;
			value ^= value >> 13;
			value *= 0xc2b2ae35u;
			value ^= value >> 16;

			return value;
		}

		#endregion

		#region LinearGradient

		/// <summary>
		/// Creates a square linear-gradient RGBA texture running left to right
		/// (or top to bottom when vertical), interpolating each channel from
		/// start to end.
		/// </summary>
		/// <param name="size">Texture side length in pixels; must be positive.</param>
		/// <param name="start">Color at the gradient origin (t = 0).</param>
		/// <param name="end">Color at the gradient end (t = 1).</param>
		/// <param name="vertical">When true the gradient runs top to bottom instead of left to right.</param>
		public static TextureData LinearGradient(int size, Color32 start, Color32 end, bool vertical = false)
		{
			if (size <= 0)
				throw new ArgumentException("Gradient size must be positive.", nameof(size));

			var texture = new TextureData(size, size, 4);

			byte[] pixel = new byte[4];

			for (int y = 0; y < size; y++)
			{
				for (int x = 0; x < size; x++)
				{
					int axis = vertical ? y : x;

					float t = size > 1
						? (float)axis / (size - 1)
						: 0f;

					LerpInto(pixel, start, end, t);

					texture.SetPixel(x, y, pixel);
				}
			}

			return texture;
		}

		#endregion

		#region RadialGradient

		/// <summary>
		/// Creates a square radial-gradient RGBA texture centered at
		/// (centerX, centerY) in normalized texture coordinates, interpolating
		/// each channel from start at the center to end at or beyond
		/// <paramref name="radius"/>.
		/// </summary>
		/// <param name="size">Texture side length in pixels; must be positive.</param>
		/// <param name="start">Color at the gradient center (t = 0).</param>
		/// <param name="end">Color at or beyond the gradient radius (t = 1).</param>
		/// <param name="centerX">Normalized center column (0-1).</param>
		/// <param name="centerY">Normalized center row (0-1).</param>
		/// <param name="radius">Normalized gradient radius; must be positive.</param>
		public static TextureData RadialGradient(
			int size,
			Color32 start,
			Color32 end,
			float centerX = 0.5f,
			float centerY = 0.5f,
			float radius = 0.5f)
		{
			if (size <= 0)
				throw new ArgumentException("Gradient size must be positive.", nameof(size));

			if (radius <= 0f)
				throw new ArgumentException("Radial gradient radius must be positive.", nameof(radius));

			var texture = new TextureData(size, size, 4);

			byte[] pixel = new byte[4];

			for (int y = 0; y < size; y++)
			{
				for (int x = 0; x < size; x++)
				{
					float u = size > 1
						? (float)x / (size - 1)
						: 0f;

					float v = size > 1
						? (float)y / (size - 1)
						: 0f;

					float dx = u - centerX;
					float dy = v - centerY;

					float distance = MathF.Sqrt(dx * dx + dy * dy) / radius;

					float t = System.Math.Min(1f, System.Math.Max(0f, distance));

					LerpInto(pixel, start, end, t);

					texture.SetPixel(x, y, pixel);
				}
			}

			return texture;
		}

		#endregion

		#region Helpers

		private static void SetFromColor(byte[] target, Color32 color)
		{
			target[0] = color.R;
			target[1] = color.G;
			target[2] = color.B;
			target[3] = color.A;
		}

		private static void LerpInto(byte[] target, Color32 start, Color32 end, float t)
		{
			target[0] = (byte)(start.R + (end.R - start.R) * t);
			target[1] = (byte)(start.G + (end.G - start.G) * t);
			target[2] = (byte)(start.B + (end.B - start.B) * t);
			target[3] = (byte)(start.A + (end.A - start.A) * t);
		}

		#endregion
	}
}