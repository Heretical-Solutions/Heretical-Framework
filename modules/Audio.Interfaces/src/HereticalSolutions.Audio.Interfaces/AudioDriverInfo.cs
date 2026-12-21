namespace HereticalSolutions.Audio
{
	/// <summary>
	/// Information about an audio driver.
	/// </summary>
	public struct AudioDriverInfo
	{
		/// <summary>Display name of the driver.</summary>
		public string Name;

		/// <summary>Description of the driver.</summary>
		public string Description;

		/// <summary>Platforms this driver supports.</summary>
		public string[] SupportedPlatforms;

		/// <summary>True if this driver is bundled with the framework.</summary>
		public bool IsBundled;
	}

	/// <summary>
	/// Settings for driver initialization.
	/// </summary>
	public struct AudioSettings
	{
		/// <summary>Requested driver name (null = auto-select).</summary>
		public string PreferredDriverName;

		/// <summary>Max concurrent voices during initialization.</summary>
		public int MaxVoices;

		/// <summary>Sample rate target (typically 44100).</summary>
		public int SampleRate;

		/// <summary>Buffer size in frames.</summary>
		public int BufferSize;

		/// <summary>True if HRTF support is required.</summary>
		public bool RequireHRTF;

		/// <summary>True if occlusion support is required.</summary>
		public bool RequireOcclusion;

		/// <summary>True if streaming support is required.</summary>
		public bool RequireStreaming;

		/// <summary>True if native codec support is required.</summary>
		public bool RequireNativeDecoding;
	}

	/// <summary>
	/// Buffer format (PCM metadata).
	/// </summary>
	public struct BufferFormat
	{
		/// <summary>Sample rate in Hz (e.g., 44100).</summary>
		public int SampleRate;

		/// <summary>Channel count (1 = mono, 2 = stereo).</summary>
		public int Channels;

		/// <summary>Bit depth (16, 24, 32).</summary>
		public int BitDepth;

		/// <summary>Size of data (in bytes).</summary>
		public int DataSize;
	}

	/// <summary>
	/// Voice playback settings (may override source defaults).
	/// </summary>
	public struct VoicePlaybackSettings
	{
		/// <summary>Volume (0..1).</summary>
		public float Volume;

		/// <summary>Pitch multiplier (typically 1.0).</summary>
		public float Pitch;

		/// <summary>Playback mode (Loop, OneShot, PingPong).</summary>
		public PlaybackMode Mode;

		/// <summary>Start time (in seconds).</summary>
		public float StartTime;

		/// <summary>Priority (0 highest).</summary>
		public int Priority;
	}

	/// <summary>
	/// Device enumeration info.
	/// </summary>
	public struct AudioDeviceInfo
	{
		/// <summary>Device identifier.</summary>
		public string Id;

		/// <summary>Device display name.</summary>
		public string Name;

		/// <summary>True if this is the system default device.</summary>
		public bool IsDefault;
	}
}
