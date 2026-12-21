namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Sink for layout output. Implementations decide the allocation strategy
	/// (pooled list, native buffer, direct mesh writer).
	/// </summary>
	public interface ITextGlyphSink
	{
		/// <summary>Called before emission with a capacity hint.</summary>
		void Prepare(int capacityHint);

		void Write(in PositionedGlyph glyph);
	}
}
