namespace HereticalSolutions.MSDF
{
	/// <summary>One laid-out glyph quad in local space, engine-free.</summary>
	public readonly struct GlyphQuad
	{
		public readonly float XMin;
		public readonly float YMin;
		public readonly float XMax;
		public readonly float YMax;

		public readonly float UMin;
		public readonly float VMin;
		public readonly float UMax;
		public readonly float VMax;

		public GlyphQuad(
			float xMin, float yMin, float xMax, float yMax,
			float uMin, float vMin, float uMax, float vMax)
		{
			XMin = xMin;
			YMin = yMin;
			XMax = xMax;
			YMax = yMax;
			UMin = uMin;
			VMin = vMin;
			UMax = uMax;
			VMax = vMax;
		}

		public float Width => XMax - XMin;

		public float Height => YMax - YMin;
	}
}
