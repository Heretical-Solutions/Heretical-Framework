using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// A single captured video frame: a pooled pixel buffer plus a <b>real,
	/// measured presentation timestamp</b> and format metadata.
	///
	/// This is the contract that makes timing correct by construction. Every
	/// frame carries <see cref="PtsTicks"/> stamped from the shared monotonic,
	/// pause-aware clock — the encoder consumes the frame's own timestamp and
	/// never fabricates one from a frame counter.
	///
	/// Lifetime: frames are pooled for zero-allocation steady-state. Call
	/// <see cref="IDisposable.Dispose"/> exactly once when done to return the
	/// buffer to its pool; <see cref="Data"/> must not be used after Dispose.
	/// </summary>
	public interface IVideoFrame
		: IDisposable
	{
		/// <summary>Frame width in pixels.</summary>
		int Width { get; }

		/// <summary>Frame height in pixels.</summary>
		int Height { get; }

		/// <summary>Pixel layout of <see cref="Data"/>.</summary>
		PixelFormat Format { get; }

		/// <summary>Bytes per row (may exceed Width * bytesPerPixel if padded).</summary>
		int StrideBytes { get; }

		/// <summary>
		/// Presentation timestamp, in <see cref="TimeBase"/> ticks, from the shared
		/// recording clock. Monotonic and pause-aware (paused wall-time is absent).
		/// </summary>
		long PtsTicks { get; }

		/// <summary>The time base <see cref="PtsTicks"/> is expressed in.</summary>
		TimeBase TimeBase { get; }

		/// <summary>
		/// The raw pixel data. <see cref="ReadOnlyMemory{T}"/> (not a span) so the
		/// frame can cross await/thread boundaries and be pinned for native encode
		/// via <c>Data.Pin()</c>. Valid until <see cref="IDisposable.Dispose"/>.
		/// </summary>
		ReadOnlyMemory<byte> Data { get; }
	}
}
