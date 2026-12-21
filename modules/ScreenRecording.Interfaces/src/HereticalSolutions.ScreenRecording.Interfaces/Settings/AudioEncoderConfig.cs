namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// The concrete audio-stream configuration an <see cref="IMuxingEncoder"/> needs
	/// to add an audio track to the container. Built by the recorder from
	/// <see cref="IAudioSettings"/>. Input samples are interleaved PCM float at this
	/// sample rate / channel count; the encoder resamples as needed.
	/// </summary>
	public readonly struct AudioEncoderConfig
	{
		public AudioEncoderConfig(
			int sampleRate,
			int channels,
			AudioCodec codec,
			int bitrateKbps)
		{
			SampleRate = sampleRate;
			Channels = channels;
			Codec = codec;
			BitrateKbps = bitrateKbps;
		}

		/// <summary>Sample rate in Hz (e.g. 48000).</summary>
		public int SampleRate { get; }

		/// <summary>Number of audio channels (1 = mono, 2 = stereo).</summary>
		public int Channels { get; }

		/// <summary>The audio codec to encode with (AAC by default).</summary>
		public AudioCodec Codec { get; }

		/// <summary>Audio bitrate in kbps.</summary>
		public int BitrateKbps { get; }

		/// <inheritdoc/>
		public override string ToString()
		{
			return $"{Codec} {SampleRate}Hz x{Channels} {BitrateKbps}kbps";
		}
	}
}
