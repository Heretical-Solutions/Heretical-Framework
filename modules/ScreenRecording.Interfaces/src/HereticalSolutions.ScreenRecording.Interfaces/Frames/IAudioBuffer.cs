using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// A single captured audio buffer: pooled interleaved PCM-float samples plus a
	/// <b>real, measured presentation timestamp</b> from the same shared clock as
	/// <see cref="IVideoFrame"/>. Because both lanes share one clock, the muxer can
	/// interleave audio and video by PTS and keep them in sync by construction.
	///
	/// Lifetime mirrors <see cref="IVideoFrame"/>: pooled; call
	/// <see cref="IDisposable.Dispose"/> exactly once to return the buffer.
	/// </summary>
	public interface IAudioBuffer
		: IDisposable
	{
		/// <summary>Sample rate in Hz (e.g. 48000).</summary>
		int SampleRate { get; }

		/// <summary>Number of interleaved channels (1 = mono, 2 = stereo).</summary>
		int Channels { get; }

		/// <summary>Number of sample frames (per-channel samples) in this buffer.</summary>
		int FrameCount { get; }

		/// <summary>
		/// Presentation timestamp, in <see cref="TimeBase"/> ticks, from the shared
		/// recording clock (the same clock driving <see cref="IVideoFrame.PtsTicks"/>).
		/// </summary>
		long PtsTicks { get; }

		/// <summary>The time base <see cref="PtsTicks"/> is expressed in.</summary>
		TimeBase TimeBase { get; }

		/// <summary>
		/// Interleaved PCM float samples (length = <see cref="FrameCount"/> *
		/// <see cref="Channels"/>). Valid until <see cref="IDisposable.Dispose"/>.
		/// </summary>
		ReadOnlyMemory<float> Samples { get; }
	}
}
