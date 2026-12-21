namespace HereticalSolutions.VideoPlayer.ImGui
{
	/// <summary>
	/// How the video frame fits the display region.
	/// </summary>
	public enum EVideoFitMode
	{
		/// <summary>Default: preserve aspect, fit inside the region; bars on the short axis.</summary>
		Letterbox,

		/// <summary>Fill the region, ignore aspect.</summary>
		Stretch,

		/// <summary>Preserve aspect, fill the region, crop overflow via UVs.</summary>
		Crop,
	}
}
