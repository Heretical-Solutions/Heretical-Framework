namespace HereticalSolutions.VideoPlayer
{
	/// <summary>
	/// The kind of media source a <see cref="VideoSource"/> points at.
	/// </summary>
	public enum EVideoSourceKind
	{
		/// <summary>Local filesystem path.</summary>
		LocalFile,

		/// <summary>HTTP(S) stream.</summary>
		Http,

		/// <summary>RTSP stream.</summary>
		Rtsp,

		/// <summary>RTMP stream.</summary>
		Rtmp,
	}
}
