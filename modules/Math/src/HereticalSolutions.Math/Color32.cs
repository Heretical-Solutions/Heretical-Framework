namespace HereticalSolutions.Math
{
	/// <summary>
	/// 32-bit RGBA color for engine-agnostic mesh/vertex data.
	/// </summary>
	public struct Color32
	{
		public byte R;

		public byte G;

		public byte B;

		public byte A;

		public Color32(byte r, byte g, byte b, byte a = 255)
		{
			R = r;
			G = g;
			B = b;
			A = a;
		}

		public static Color32 White => new Color32(255, 255, 255, 255);

		public override string ToString()
		{
			return $"Color32({R}, {G}, {B}, {A})";
		}
	}
}
