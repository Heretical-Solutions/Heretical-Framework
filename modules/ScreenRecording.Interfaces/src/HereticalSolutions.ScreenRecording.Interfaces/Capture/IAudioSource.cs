using System;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// A source of timestamped audio buffers (a "push" producer), the audio
	/// counterpart of <see cref="ICaptureSource"/>. Buffers are pushed via
	/// <see cref="BufferReady"/> and timestamped from the <b>same</b> shared clock
	/// as the video lane, enabling the muxer to keep A/V in sync.
	///
	/// Implementations: Unity AudioRenderer (final mix), Microphone,
	/// OS loopback — additive behind this seam.
	/// </summary>
	public interface IAudioSource
		: IAsyncDisposable
	{
		/// <summary>Whether audio capture is possible on this platform/state.</summary>
		bool IsAvailable { get; }

		/// <summary>Whether the source is currently producing buffers.</summary>
		bool IsCapturing { get; }

		/// <summary>The kind of audio this source captures.</summary>
		AudioSourceKind Kind { get; }

		/// <summary>Configures the source. Must be called before StartCaptureAsync.</summary>
		ValueTask InitializeAsync(IAudioSettings settings, CancellationToken ct);

		/// <summary>Begins producing buffers via <see cref="BufferReady"/>.</summary>
		ValueTask StartCaptureAsync(CancellationToken ct);

		/// <summary>Halts buffer production (resumable). Used for pause.</summary>
		ValueTask StopCaptureAsync(CancellationToken ct);

		/// <summary>
		/// Raised once per produced buffer, with its real presentation timestamp
		/// already stamped from the shared clock. Handlers must be fast; ownership
		/// of the buffer transfers to the handler.
		/// </summary>
		event Action<IAudioBuffer> BufferReady;
	}
}
