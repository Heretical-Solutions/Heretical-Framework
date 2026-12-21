namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Concrete <see cref="IAudioSettings"/> with sensible defaults. Only used when
	/// the recording mode includes audio.
	/// </summary>
	public sealed class AudioSettings
		: IAudioSettings
	{
		public AudioSourceKind Source { get; set; }

		public AudioCodec Codec { get; set; }

		public int Bitrate { get; set; }

		public int SampleRate { get; set; }

		public int Channels { get; set; }

		public string DeviceName { get; set; }

		public AudioSettings()
		{
			Source = AudioSourceKind.GameAudio;
			Codec = AudioCodec.AAC;
			Bitrate = 128;
			SampleRate = 48000;
			Channels = 2;
			DeviceName = null;
		}

		public static AudioSettings CreateDefault()
		{
			return new AudioSettings();
		}

		public static AudioSettings CreateHighQuality()
		{
			return new AudioSettings
			{
				Bitrate = 192,
				SampleRate = 48000,
				Channels = 2,
			};
		}
	}
}
