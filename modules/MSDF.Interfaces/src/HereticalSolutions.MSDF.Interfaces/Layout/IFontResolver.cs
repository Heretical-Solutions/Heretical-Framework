namespace HereticalSolutions.MSDF
{
	/// <summary>Resolves font names to font data (used by rich-text <c>&lt;font&gt;</c> tags).</summary>
	public interface IFontResolver
	{
		IReadOnlyMSDFFont GetFont(string name);
	}
}
