using System;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Turns timestamped video frames into encoded output (the video half of the
	/// pipeline backend). The concrete backend is chosen by the composing
	/// <see cref="IMuxingEncoderFactory"/>.
	///
	/// The encoder consumes each frame's own <see cref="IVideoFrame.PtsTicks"/> —
	/// it never fabricates timestamps from a frame counter.
	///
	/// Ownership: <see cref="EncodeAsync"/> does <b>not</b> take ownership of the
	/// frame; the caller disposes it after the call returns. The encoder must not
	/// retain <see cref="IVideoFrame.Data"/> beyond the call (it copies/pins what
	/// it needs synchronously).
	/// </summary>
	public interface IVideoEncoder
		: IAsyncDisposable
	{
		/// <summary>Configures the encoder. Must be called before EncodeAsync.</summary>
		ValueTask InitializeAsync(EncoderConfig config, CancellationToken ct);

		/// <summary>
		/// Encodes one frame using its real <see cref="IVideoFrame.PtsTicks"/>.
		/// </summary>
		ValueTask EncodeAsync(IVideoFrame frame, CancellationToken ct);

		/// <summary>
		/// Flushes the encoder and writes the container trailer (the container's
		/// index/terminator). Must be awaited before the file is considered valid;
		/// the recorder awaits this inside StopAsync.
		/// </summary>
		ValueTask FinalizeAsync(CancellationToken ct);
	}
}
