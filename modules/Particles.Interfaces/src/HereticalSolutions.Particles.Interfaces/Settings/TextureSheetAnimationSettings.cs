using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Texture sheet animation (flipbook): animates the particle's UV frame over its life
	/// within a tile grid on the texture. Computed in the CPU-expand render path (UV
	/// scale/offset per particle) — no pool field needed. GPU-expand gets it via the vertex
	/// shader later.
	/// </summary>
	[Serializable]
	public struct TextureSheetAnimationSettings
	{
		public bool Enabled;

		/// <summary>Horizontal tile count.</summary>
		public int TilesX;

		/// <summary>Vertical tile count.</summary>
		public int TilesY;

		/// <summary>Frame progression over normalized lifetime, 0..1 across the tile grid
		/// (curve lets you hold/ping-pong frames). Evaluated × Cycles.</summary>
		public MinMaxCurve FrameOverTime;

		/// <summary>How many times the animation loops across the particle's life.</summary>
		public float Cycles;

		public static TextureSheetAnimationSettings Default
		{
			get
			{
				return new TextureSheetAnimationSettings
				{
					Enabled = false,
					TilesX = 1,
					TilesY = 1,
					FrameOverTime = MinMaxCurve.FromCurve(FloatCurve.LinearZeroToOne()),
					Cycles = 1f,
				};
			}
		}
	}
}
