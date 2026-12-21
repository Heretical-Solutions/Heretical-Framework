using System.Collections.Generic;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Concrete <see cref="IRecordingCapabilities"/>. Built by the platform
	/// composition layer from real runtime probes — honest capabilities only.
	/// </summary>
	public sealed class RecordingCapabilities
		: IRecordingCapabilities
	{
		public bool IsSupported { get; set; }

		public bool CanCaptureScreen { get; set; }

		public bool CanCaptureAudio { get; set; }

		public bool SupportsPause { get; set; }

		public IReadOnlyList<VideoCodec> Codecs { get; set; }

		public IReadOnlyList<AudioCodec> AudioCodecs { get; set; }

		public IReadOnlyList<CaptureSourceKind> Sources { get; set; }

		public IReadOnlyList<RecordingMode> Modes { get; set; }

		public IReadOnlyList<Display> AvailableDisplays { get; set; }

		public IReadOnlyList<AudioDevice> AvailableAudioDevices { get; set; }

		public string Implementation { get; set; }

		public string Limitations { get; set; }

		public RecordingCapabilities()
		{
			Codecs = new VideoCodec[0];
			AudioCodecs = new AudioCodec[0];
			Sources = new CaptureSourceKind[0];
			Modes = new RecordingMode[0];
			AvailableDisplays = new Display[0];
			AvailableAudioDevices = new AudioDevice[0];
			Implementation = string.Empty;
			Limitations = string.Empty;
		}

		/// <summary>Creates an "unsupported" capabilities report with a reason.</summary>
		public static RecordingCapabilities CreateUnsupported(string reason)
		{
			return new RecordingCapabilities
			{
				IsSupported = false,
				CanCaptureScreen = false,
				CanCaptureAudio = false,
				SupportsPause = false,
				Implementation = "Unsupported",
				Limitations = reason ?? string.Empty,
			};
		}
	}
}
