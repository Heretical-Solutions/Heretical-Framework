namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Video codecs the recorder can request. The set actually usable at runtime
	/// is reported by <see cref="IRecordingCapabilities.Codecs"/> (built from the
	/// encoder probe); not every backend implements every member.
	/// </summary>
	public enum VideoCodec
	{
		/// <summary>VP9 (libvpx-vp9). Default — BSD license, good quality/size.</summary>
		VP9,

		/// <summary>AV1 (SVT-AV1). Modern, efficient; BSD-3 license.</summary>
		AV1,

		/// <summary>H.264 / AVC (openh264). Max compatibility; BSD license.</summary>
		H264,

		/// <summary>VP8 (libvpx). Legacy, kept for completeness.</summary>
		VP8,

		/// <summary>H.265 / HEVC. Not available in LGPL builds (x265 is GPL); reserved.</summary>
		H265,
	}
}
