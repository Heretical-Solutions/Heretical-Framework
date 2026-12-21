using System;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// A video encoder that additionally muxes audio into the <b>same</b>
	/// container, interleaving audio and video packets by their shared-clock
	/// presentation timestamps so they stay in sync by construction. Used when
	/// <see cref="IRecordingConfiguration.Mode"/> is
	/// <see cref="RecordingMode.VideoAudio"/>.
	///
	/// Adding an audio stream requires the backend's container writer to support
	/// a second (audio) track alongside the video track.
	/// </summary>
	public interface IMuxingEncoder
		: IVideoEncoder
	{
		/// <summary>
		/// Initializes the encoder with both a video and an audio stream (overload
		/// of <see cref="IVideoEncoder.InitializeAsync"/> used for
		/// <see cref="RecordingMode.VideoAudio"/>). Must be called before any
		/// Encode/EncodeAudio.
		/// </summary>
		ValueTask InitializeAsync(
			EncoderConfig videoConfig,
			AudioEncoderConfig audioConfig,
			CancellationToken ct);

		/// <summary>
		/// Encodes one audio buffer using its real <see cref="IAudioBuffer.PtsTicks"/>
		/// and interleaves it with the video stream by PTS. Does not take ownership
		/// of the buffer.
		/// </summary>
		ValueTask EncodeAudioAsync(IAudioBuffer buffer, CancellationToken ct);
	}
}
