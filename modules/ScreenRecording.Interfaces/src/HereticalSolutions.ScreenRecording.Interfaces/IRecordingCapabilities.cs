using System.Collections.Generic;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Describes what the <b>active</b> recording backend can actually do. Built
	/// from real runtime probes (encoder availability, capture availability) —
	/// honest capabilities only; never advertises unimplemented features.
	/// </summary>
	public interface IRecordingCapabilities
	{
		/// <summary>Whether any recording is supported on this platform.</summary>
		bool IsSupported { get; }

		/// <summary>Whether screen/video capture is available.</summary>
		bool CanCaptureScreen { get; }

		/// <summary>Whether audio capture is available (an IAudioSource + muxed encoder exist).</summary>
		bool CanCaptureAudio { get; }

		/// <summary>Whether pause/resume is supported.</summary>
		bool SupportsPause { get; }

		/// <summary>Video codecs the active encoder can actually produce (from the encoder probe).</summary>
		IReadOnlyList<VideoCodec> Codecs { get; }

		/// <summary>Audio codecs available (empty when audio is unsupported).</summary>
		IReadOnlyList<AudioCodec> AudioCodecs { get; }

		/// <summary>The kinds of capture sources available.</summary>
		IReadOnlyList<CaptureSourceKind> Sources { get; }

		/// <summary>The recording modes supported (validated against configuration).</summary>
		IReadOnlyList<RecordingMode> Modes { get; }

		/// <summary>Displays that can be captured (may be empty if not enumerable).</summary>
		IReadOnlyList<Display> AvailableDisplays { get; }

		/// <summary>Audio input devices available (may be empty if not enumerable).</summary>
		IReadOnlyList<AudioDevice> AvailableAudioDevices { get; }

		/// <summary>Human-readable name of the active implementation/backend.</summary>
		string Implementation { get; }

		/// <summary>Any platform-specific limitations or notes.</summary>
		string Limitations { get; }
	}
}
