using System;
using System.Text;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Concrete <see cref="IRecordingConfiguration"/>. Use the presets or compose
	/// your own settings; validate with <see cref="Validate"/>.
	/// </summary>
	public sealed class RecordingConfiguration
		: IRecordingConfiguration
	{
		public string OutputFilePath { get; set; }

		public RecordingMode Mode { get; set; }

		public IVideoSettings Video { get; set; }

		public IAudioSettings Audio { get; set; }

		public IEncoderSettings Encoder { get; set; }

		public RecordingConfiguration(
			string outputFilePath,
			RecordingMode mode = RecordingMode.VideoOnly,
			IVideoSettings video = null,
			IAudioSettings audio = null,
			IEncoderSettings encoder = null)
		{
			OutputFilePath = outputFilePath;
			Mode = mode;
			Video = video ?? VideoSettings.CreateDefault();
			Audio = audio ?? AudioSettings.CreateDefault();
			Encoder = encoder ?? EncoderSettings.CreateDefault();
		}

		public static RecordingConfiguration CreateDefault(
			string outputFilePath,
			RecordingMode mode = RecordingMode.VideoOnly)
		{
			return new RecordingConfiguration(
				outputFilePath,
				mode,
				VideoSettings.CreateDefault(),
				AudioSettings.CreateDefault(),
				EncoderSettings.CreateDefault());
		}

		public static RecordingConfiguration CreateHighQuality(
			string outputFilePath,
			RecordingMode mode = RecordingMode.VideoOnly)
		{
			return new RecordingConfiguration(
				outputFilePath,
				mode,
				VideoSettings.CreateHighQuality(),
				AudioSettings.CreateHighQuality(),
				EncoderSettings.CreateHighQuality());
		}

		public static RecordingConfiguration CreatePerformance(
			string outputFilePath,
			RecordingMode mode = RecordingMode.VideoOnly)
		{
			return new RecordingConfiguration(
				outputFilePath,
				mode,
				VideoSettings.CreatePerformance(),
				AudioSettings.CreateDefault(),
				EncoderSettings.CreatePerformance());
		}

		/// <summary>
		/// Validates structural correctness and (when <paramref name="capabilities"/>
		/// is provided) compatibility with the active backend. Returns true if valid;
		/// otherwise false with a human-readable <paramref name="reason"/>.
		/// </summary>
		public bool Validate(IRecordingCapabilities capabilities, out string reason)
		{
			var sb = new StringBuilder();

			if (string.IsNullOrWhiteSpace(OutputFilePath))
			{
				sb.Append("Output file path is empty. ");
			}

			if (Video == null)
			{
				sb.Append("Video settings are missing. ");
			}
			else
			{
				if (Video.FrameRate <= 0)
				{
					sb.Append("Frame rate must be positive. ");
				}

				if (Video.Resolution.Width <= 0 || Video.Resolution.Height <= 0)
				{
					sb.Append("Resolution must be positive. ");
				}
			}

			if (Encoder == null)
			{
				sb.Append("Encoder settings are missing. ");
			}

			if (Mode == RecordingMode.VideoAudio)
			{
				if (Audio == null)
				{
					sb.Append("Audio settings are required for VideoAudio mode. ");
				}
				else
				{
					if (Audio.Source == AudioSourceKind.None)
					{
						sb.Append("Audio source is None but mode is VideoAudio. ");
					}

					if (Audio.SampleRate <= 0)
					{
						sb.Append("Audio sample rate must be positive. ");
					}

					if (Audio.Channels <= 0)
					{
						sb.Append("Audio channels must be positive. ");
					}
				}
			}

			// Capability compatibility (only when capabilities are provided).
			if (capabilities != null)
			{
				if (!capabilities.IsSupported)
				{
					sb.Append("Screen recording is not supported on this platform. ");
				}
				else
				{
					if (!capabilities.CanCaptureScreen)
					{
						sb.Append("Screen capture is not available. ");
					}

					if (Mode == RecordingMode.VideoAudio && !capabilities.CanCaptureAudio)
					{
						sb.Append("Audio recording requested (VideoAudio) but audio capture is not available. ");
					}

					if (Video != null &&
						capabilities.Codecs != null &&
						capabilities.Codecs.Count > 0 &&
						!ContainsCodec(capabilities, Video.Codec))
					{
						sb.Append($"Video codec {Video.Codec} is not available in the active backend. ");
					}

					if (capabilities.Modes != null &&
						capabilities.Modes.Count > 0 &&
						!ContainsMode(capabilities, Mode))
					{
						sb.Append($"Recording mode {Mode} is not supported by the active backend. ");
					}
				}
			}

			reason = sb.ToString().Trim();
			return reason.Length == 0;
		}

		private static bool ContainsCodec(IRecordingCapabilities capabilities, VideoCodec codec)
		{
			for (int i = 0; i < capabilities.Codecs.Count; i++)
			{
				if (capabilities.Codecs[i] == codec)
				{
					return true;
				}
			}

			return false;
		}

		private static bool ContainsMode(IRecordingCapabilities capabilities, RecordingMode mode)
		{
			for (int i = 0; i < capabilities.Modes.Count; i++)
			{
				if (capabilities.Modes[i] == mode)
				{
					return true;
				}
			}

			return false;
		}
	}
}
