using HereticalSolutions.Math;

namespace HereticalSolutions.TextureGeneration
{
	/// <summary>
	/// Default <see cref="ITextureFactory"/> implementation: a typed facade
	/// over the <see cref="TexturePrimitives"/> generators.
	/// </summary>
	public class TextureFactory : ITextureFactory
	{
		/// <summary>Creates a 1x1 solid-color RGBA texture.</summary>
		/// <param name="color">The pixel color.</param>
		public TextureData CreateSolid(Color32 color)
		{
			return TexturePrimitives.Solid(color);
		}

		/// <summary>
		/// Creates a square checkerboard RGBA texture with cells of
		/// max(1, size / cells) pixels.
		/// </summary>
		/// <param name="size">Texture side length in pixels; must be positive.</param>
		/// <param name="cells">Checker cells per side; must be at least 1.</param>
		/// <param name="colorA">Color of even-parity cells.</param>
		/// <param name="colorB">Color of odd-parity cells.</param>
		public TextureData CreateChecker(int size, int cells, Color32 colorA, Color32 colorB)
		{
			return TexturePrimitives.Checker(size, cells, colorA, colorB);
		}

		/// <summary>
		/// Creates a square seeded value-noise RGBA texture (grayscale in RGB,
		/// opaque alpha); the same parameters always produce identical pixels.
		/// </summary>
		/// <param name="size">Texture side length in pixels; must be positive.</param>
		/// <param name="seed">Deterministic noise seed.</param>
		/// <param name="cells">Lattice cells across the texture; must be at least 1.</param>
		public TextureData CreateValueNoise(int size, int seed, int cells = 8)
		{
			return TexturePrimitives.ValueNoise(size, seed, cells);
		}

		/// <summary>
		/// Creates a square linear-gradient RGBA texture running left to right
		/// (or top to bottom when vertical).
		/// </summary>
		/// <param name="size">Texture side length in pixels; must be positive.</param>
		/// <param name="start">Color at the gradient origin (t = 0).</param>
		/// <param name="end">Color at the gradient end (t = 1).</param>
		/// <param name="vertical">When true the gradient runs top to bottom instead of left to right.</param>
		public TextureData CreateLinearGradient(int size, Color32 start, Color32 end, bool vertical = false)
		{
			return TexturePrimitives.LinearGradient(size, start, end, vertical);
		}

		/// <summary>
		/// Creates a square radial-gradient RGBA texture centered at
		/// (centerX, centerY) in normalized texture coordinates.
		/// </summary>
		/// <param name="size">Texture side length in pixels; must be positive.</param>
		/// <param name="start">Color at the gradient center (t = 0).</param>
		/// <param name="end">Color at or beyond the gradient radius (t = 1).</param>
		/// <param name="centerX">Normalized center column (0-1).</param>
		/// <param name="centerY">Normalized center row (0-1).</param>
		/// <param name="radius">Normalized gradient radius; must be positive.</param>
		public TextureData CreateRadialGradient(
			int size,
			Color32 start,
			Color32 end,
			float centerX = 0.5f,
			float centerY = 0.5f,
			float radius = 0.5f)
		{
			return TexturePrimitives.RadialGradient(size, start, end, centerX, centerY, radius);
		}
	}
}