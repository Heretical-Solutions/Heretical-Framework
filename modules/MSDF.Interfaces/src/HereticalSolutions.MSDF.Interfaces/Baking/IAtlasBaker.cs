using System.Collections.Generic;

namespace HereticalSolutions.MSDF
{
	/// <summary>Bakes an MSDF atlas from a font file. Editor/standalone only.</summary>
	public interface IAtlasBaker
	{
		/// <summary>All codepoints the font file supports.</summary>
		HashSet<uint> GetSupportedCodepoints(string fontFilePath);

		/// <summary>
		/// Bakes per <paramref name="settings"/>. User-facing failures return a report
		/// with <c>Success = false</c> and a descriptive error — never throw.
		/// </summary>
		AtlasBakeReport Bake(AtlasBakeSettings settings, out AtlasBakeResult result);
	}
}
