using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// One vertex of a CPU-expanded particle quad. Layout is fixed (Position/Color/UV)
	/// so any driver can build a matching vertex declaration without reflection.
	/// Stride = 36 bytes.
	/// </summary>
	public readonly struct ParticleVertex
	{
		/// <summary>World-space vertex position.</summary>
		public readonly Vector3 Position;

		/// <summary>Vertex color (RGBA).</summary>
		public readonly Vector4 Color;

		/// <summary>Texture coordinate (0..1 across the quad).</summary>
		public readonly Vector2 UV;

		public ParticleVertex(Vector3 position, Vector4 color, Vector2 uv)
		{
			Position = position;
			Color = color;
			UV = uv;
		}

		/// <summary>Size in bytes (36).</summary>
		public const int SizeInBytes = 36;
	}
}
