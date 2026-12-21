namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Audio codecs the recorder can request when recording audio. Not every
	/// backend implements every member.
	/// </summary>
	public enum AudioCodec
	{
		/// <summary>AAC. Default — compatible with MP4 and MKV.</summary>
		AAC,

		/// <summary>Opus. Best for voice; MKV/WebM containers.</summary>
		Opus,

		/// <summary>MP3.</summary>
		MP3,

		/// <summary>Vorbis.</summary>
		Vorbis,

		/// <summary>Uncompressed PCM.</summary>
		PCM,

		/// <summary>Lossless FLAC.</summary>
		FLAC,
	}
}
