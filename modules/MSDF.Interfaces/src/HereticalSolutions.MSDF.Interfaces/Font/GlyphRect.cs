namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Axis-aligned rectangle with left/bottom/right/top edges, in em-space or normalized UV space.
	/// </summary>
	public readonly struct GlyphRect
	{
		public readonly float Left;

		public readonly float Bottom;

		public readonly float Right;

		public readonly float Top;

		public GlyphRect(float left, float bottom, float right, float top)
		{
			Left = left;
			Bottom = bottom;
			Right = right;
			Top = top;
		}

		public float Width => Right - Left;

		public float Height => Top - Bottom;

		public static readonly GlyphRect Zero = new GlyphRect(0f, 0f, 0f, 0f);

		public bool Equals(GlyphRect other)
		{
			return Left.Equals(other.Left)
				&& Bottom.Equals(other.Bottom)
				&& Right.Equals(other.Right)
				&& Top.Equals(other.Top);
		}

		public override bool Equals(object obj) => obj is GlyphRect other && Equals(other);

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = Left.GetHashCode();
				hash = (hash * 397) ^ Bottom.GetHashCode();
				hash = (hash * 397) ^ Right.GetHashCode();
				hash = (hash * 397) ^ Top.GetHashCode();
				return hash;
			}
		}

		public override string ToString() => $"[L{Left} B{Bottom} R{Right} T{Top}]";
	}
}
