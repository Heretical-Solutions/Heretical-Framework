namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Audio settings for a recording. Only used when
	/// <see cref="IRecordingConfiguration.Mode"/> is
	/// <see cref="RecordingMode.VideoAudio"/>.
	/// </summary>
	public interface IAudioSettings
	{
		/// <summary>The logical audio source to capture.</summary>
		AudioSourceKind Source { get; set; }

		/// <summary>The audio codec to encode with.</summary>
		AudioCodec Codec { get; set; }

		/// <summary>Audio bitrate in kbps.</summary>
		int Bitrate { get; set; }

		/// <summary>Sample rate in Hz (e.g. 44100, 48000).</summary>
		int SampleRate { get; set; }

		/// <summary>Number of audio channels (1 = mono, 2 = stereo).</summary>
		int Channels { get; set; }

		/// <summary>Specific device name/id, or null for the default.</summary>
		string DeviceName { get; set; }
	}
}
