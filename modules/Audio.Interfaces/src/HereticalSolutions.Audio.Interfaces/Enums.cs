namespace HereticalSolutions.Audio
{
	/// <summary>
	/// All driver capability flags (bitmask).
	/// </summary>
	[System.Flags]
	public enum AudioDriverCapabilities : ulong
	{
		None            = 0,
		Playback        = 1 << 0,
		Streaming       = 1 << 1,
		Spatial         = 1 << 2,
		HRTF            = 1 << 3,
		Occlusion       = 1 << 4,
		Environmental   = 1 << 5,
		Ambisonics      = 1 << 6,
		CustomHRTF      = 1 << 7,
		NativeDecode    = 1 << 8,
		NativeAnalysis  = 1 << 9,
		MixingGraph     = 1 << 10,
		MultiChannel    = 1 << 11,
		DeviceEnum      = 1 << 12,
		Loopback        = 1 << 13,

		ExternalVoice   = 1 << 14,
	}

	/// <summary>
	/// Distance attenuation model.
	/// </summary>
	public enum DistanceModel { None, Inverse, Linear, Exponential }

	/// <summary>
	/// HRTF mode.
	/// </summary>
	public enum HRTFMode { Off, Auto, Forced, Custom }

	/// <summary>
	/// Playback mode.
	/// </summary>
	public enum PlaybackMode { OneShot, Loop, PingPong }

	/// <summary>
	/// Playback state.
	/// </summary>
	public enum AudioPlaybackState { Stopped, Playing, Paused }

	/// <summary>
	/// Voice state.
	/// </summary>
	public enum VoiceState { Stopped, Paused, Playing }

	/// <summary>
	/// Buffer state.
	/// </summary>
	public enum BufferState { Loading, Ready, Failed }

	/// <summary>
	/// Audio format enumeration.
	/// </summary>
	public enum AudioFormat { Wav, Mp3, Ogg, Flac, Aac, Opus }

	/// <summary>
	/// Audio backend.
	/// </summary>
	public enum AudioBackend
	{
		Unknown, SoLoud, MiniAudio, OpenALSoft,
		Sdl, ResonanceAudio, SteamAudio, UnityNative
	}

	/// <summary>
	/// Audio effect types.
	/// </summary>
	public enum EffectType
	{
		Reverb,
		Echo,
		Chorus,
		Distortion,
		Compressor,
		Limiter,
		Gate,
		Equalizer,
		Flanger,
		Filter,
		LFO,
	}
}
