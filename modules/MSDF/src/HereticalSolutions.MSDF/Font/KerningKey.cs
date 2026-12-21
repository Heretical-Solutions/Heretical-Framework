namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Shared key composition for kerning pairs. Uses the full 32-bit codepoint range
	/// (<c>((long)first &lt;&lt; 32) | (uint)second</c>) so astral-plane pairs are
	/// representable without collisions — unlike the legacy module's
	/// <c>(first &lt;&lt; 16) | second</c>, which truncated at 16 bits.
	/// </summary>
	public static class KerningKey
	{
		public static long Compose(int first, int second)
		{
			return ((long)first << 32) | (uint)second;
		}

		public static void Decompose(long key, out int first, out int second)
		{
			first = (int)(key >> 32);
			second = (int)(key & 0xFFFFFFFFL);
		}
	}
}
