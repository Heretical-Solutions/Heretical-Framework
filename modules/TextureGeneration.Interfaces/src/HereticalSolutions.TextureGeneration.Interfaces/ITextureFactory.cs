using HereticalSolutions.Math;

namespace HereticalSolutions.TextureGeneration
{
	/// <summary>
	/// Factory for the framework's procedural texture primitives: solid color,
	/// checkerboard, seeded value noise, and linear/radial gradients. Mirrors
	/// the mesh factory pattern — a typed facade over the primitive generators
	/// that produces the <see cref="TextureData"/> interchange currency.
	/// </summary>
	public interface ITextureFactory
	{
		/// <summary>Creates a 1x1 solid-color RGBA texture.</summary>
		/// <param name="color">The pixel color.</param>
		TextureData CreateSolid(Color32 color);

		/// <summary>
		/// Creates a square checkerboard RGBA texture. Cell size is
		/// max(1, size / cells); a cell is color A when the sum of its column
		/// and row indices is even, color B otherwise.
		/// </summary>
		/// <param name="size">Texture side length in pixels; must be positive.</param>
		/// <param name="cells">Checker cells per side; must be at least 1.</param>
		/// <param name="colorA">Color of even-parity cells.</param>
		/// <param name="colorB">Color of odd-parity cells.</param>
		TextureData CreateChecker(int size, int cells, Color32 colorA, Color32 colorB);

		/// <summary>
		/// Creates a square seeded value-noise RGBA texture: a deterministic
		/// integer-hash lattice interpolated with smoothstep, written as
		/// grayscale in RGB with opaque alpha. The same size, seed, and cell
		/// count always produce identical pixels.
		/// </summary>
		/// <param name="size">Texture side length in pixels; must be positive.</param>
		/// <param name="seed">Deterministic noise seed.</param>
		/// <param name="cells">Lattice cells across the texture; must be at least 1.</param>
		TextureData CreateValueNoise(int size, int seed, int cells = 8);

		/// <summary>
		/// Creates a square linear-gradient RGBA texture running left to right
		/// (or top to bottom when vertical), interpolating each channel from
		/// start to end.
		/// </summary>
		/// <param name="size">Texture side length in pixels; must be positive.</param>
		/// <param name="start">Color at the gradient origin (t = 0).</param>
		/// <param name="end">Color at the gradient end (t = 1).</param>
		/// <param name="vertical">When true the gradient runs top to bottom instead of left to right.</param>
		TextureData CreateLinearGradient(int size, Color32 start, Color32 end, bool vertical = false);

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
		TextureData CreateRadialGradient(int size, Color32 start, Color32 end, float centerX = 0.5f, float centerY = 0.5f, float radius = 0.5f);
	}
}