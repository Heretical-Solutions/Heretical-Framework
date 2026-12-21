using System;
using System.Collections.Generic;

namespace HereticalSolutions.ScreenRecording.Encoder.Raw
{
	/// <summary>
	/// Honest capabilities for the uncompressed RIFF/AVI encoder backend.
	///
	/// This backend writes <b>uncompressed</b> video (raw BI_RGB frames) and, when
	/// audio is muxed, uncompressed 16-bit PCM. It implements <b>no</b> compressed
	/// video codec: the <see cref="Codecs"/> list is therefore empty, because
	/// <see cref="VideoCodec"/> has no uncompressed member and reporting a
	/// compressed codec (VP9/AV1/H.264/…) would advertise a feature this backend
	/// does not deliver. Non-empty codec lists require a compressed backend.
	///
	/// The encoder backend carries no capture source, so the capture flags and the
	/// capture-related lists are reported from the composition's perspective: this
	/// type describes the encoder's own output, not a recorder.
	/// </summary>
	public sealed class RawRecordingCapabilities
		: IRecordingCapabilities
	{
		private static readonly VideoCodec[] NoCodecs = Array.Empty<VideoCodec>();

		private static readonly AudioCodec[] PcmAudio = { AudioCodec.PCM };

		private static readonly CaptureSourceKind[] NoSources = Array.Empty<CaptureSourceKind>();

		private static readonly RecordingMode[] SupportedModes = { RecordingMode.VideoOnly, RecordingMode.VideoAudio };

		private static readonly Display[] NoDisplays = Array.Empty<Display>();

		private static readonly AudioDevice[] NoAudioDevices = Array.Empty<AudioDevice>();

		/// <inheritdoc/>
		public bool IsSupported => true;

		/// <inheritdoc/>
		/// <remarks>This backend encodes frames; it is not a capture source.</remarks>
		public bool CanCaptureScreen => false;

		/// <inheritdoc/>
		/// <remarks>Audio can be muxed once supplied; this backend performs no capture.</remarks>
		public bool CanCaptureAudio => false;

		/// <inheritdoc/>
		public bool SupportsPause => true;

		/// <inheritdoc/>
		/// <remarks>
		/// Empty by design: the uncompressed backend implements no compressed codec.
		/// </remarks>
		public IReadOnlyList<VideoCodec> Codecs => NoCodecs;

		/// <inheritdoc/>
		/// <remarks>PCM only; the muxed audio path is uncompressed 16-bit PCM.</remarks>
		public IReadOnlyList<AudioCodec> AudioCodecs => PcmAudio;

		/// <inheritdoc/>
		public IReadOnlyList<CaptureSourceKind> Sources => NoSources;

		/// <inheritdoc/>
		public IReadOnlyList<RecordingMode> Modes => SupportedModes;

		/// <inheritdoc/>
		public IReadOnlyList<Display> AvailableDisplays => NoDisplays;

		/// <inheritdoc/>
		public IReadOnlyList<AudioDevice> AvailableAudioDevices => NoAudioDevices;

		/// <inheritdoc/>
		public string Implementation => "Uncompressed RIFF/AVI (raw video + PCM audio)";

		/// <inheritdoc/>
		public string Limitations =>
			"Uncompressed only: no compressed video codec is implemented, so Codecs is empty. " +
			"Output is large; video is written as raw BI_RGB frames and audio as uncompressed 16-bit PCM.";
	}
}
