namespace HereticalSolutions.MSDF
{
	/// <summary>Engine-free RGBA color (float channels, 0..1).</summary>
	public readonly struct GlyphColor
	{
		public readonly float R;
		public readonly float G;
		public readonly float B;
		public readonly float A;

		public GlyphColor(float r, float g, float b, float a)
		{
			R = r;
			G = g;
			B = b;
			A = a;
		}

		public static readonly GlyphColor White = new GlyphColor(1f, 1f, 1f, 1f);

		public static readonly GlyphColor Black = new GlyphColor(0f, 0f, 0f, 1f);

		public override string ToString() => $"({R:F2},{G:F2},{B:F2},{A:F2})";
	}
}
