namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Maps <see cref="NoiseQuality"/> to a concrete octave count for fractal noise.
	/// </summary>
	public static class NoiseQualityExtensions
	{
		/// <summary>Octave count for a quality level (Low=1, Medium=2, High=4).</summary>
		public static int ToOctaves(this NoiseQuality quality)
		{
			switch (quality)
			{
				case NoiseQuality.Low: return 1;
				case NoiseQuality.Medium: return 2;
				case NoiseQuality.High: return 4;
				default: return 2;
			}
		}
	}
}
