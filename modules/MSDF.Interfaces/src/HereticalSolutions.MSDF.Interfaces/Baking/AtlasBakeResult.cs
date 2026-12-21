namespace HereticalSolutions.MSDF
{
	/// <summary>Successful bake output: RGBA8 pixels plus populated font data.</summary>
	public class AtlasBakeResult
	{
		public byte[] TexturePixels;

		public int Width;

		public int Height;

		/// <summary>Runtime font view (concrete: MSDFFontData; typed as the interface to
		/// keep the Interfaces assembly free of implementation references).</summary>
		public IReadOnlyMSDFFont FontData;

		public string BakeHash;
	}
}
