using System;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// A source of timestamped video frames (a "push" producer). Implementations:
	/// Unity Game view / Camera / RenderTexture / region capture, and
	/// later OS-native screen capture — all behind this one seam.
	///
	/// Frames are pushed via <see cref="FrameReady"/>; the recorder subscribes and
	/// enqueues them into its bounded queue. Each pushed frame's ownership
	/// transfers to the receiver, which must dispose it exactly once.
	///
	/// Lifecycle: <see cref="InitializeAsync"/> configures the source;
	/// <see cref="StartCaptureAsync"/> begins frame production;
	/// <see cref="StopCaptureAsync"/> halts production (lightweight, resumable —
	/// used for pause); <see cref="IAsyncDisposable.DisposeAsync"/> tears down.
	/// </summary>
	public interface ICaptureSource
		: IAsyncDisposable
	{
		/// <summary>Whether capture is possible on this platform/state.</summary>
		bool IsAvailable { get; }

		/// <summary>Whether the source is currently producing frames.</summary>
		bool IsCapturing { get; }

		/// <summary>The kind of visual source this is.</summary>
		CaptureSourceKind Kind { get; }

		/// <summary>Configures the source. Must be called before StartCaptureAsync.</summary>
		ValueTask InitializeAsync(IVideoSettings settings, CancellationToken ct);

		/// <summary>Begins producing frames via <see cref="FrameReady"/>.</summary>
		ValueTask StartCaptureAsync(CancellationToken ct);

		/// <summary>Halts frame production (resumable). Used for pause.</summary>
		ValueTask StopCaptureAsync(CancellationToken ct);

		/// <summary>
		/// Raised once per produced frame, with the frame's real presentation
		/// timestamp already stamped from the shared clock. Handlers must be fast
		/// (enqueue and return); ownership of the frame transfers to the handler.
		/// </summary>
		event Action<IVideoFrame> FrameReady;
	}
}
