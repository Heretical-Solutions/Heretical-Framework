using System;
using System.Buffers;
using System.Collections.Generic;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Pool of reusable <see cref="PooledFrame"/>s and their pixel buffers, for a
	/// zero-allocation steady-state frame path. Buffers come from
	/// <see cref="ArrayPool{Byte}.Shared"/>; frame objects are reused.
	///
	/// Thread-safe. Not static — each recorder owns its pool(s).
	/// </summary>
	public sealed class FramePool
	{
		private readonly object gate = new object();
		private readonly Stack<PooledFrame> frameCache = new Stack<PooledFrame>();

		/// <summary>
		/// Rents a frame whose buffer holds at least <paramref name="minBytes"/>.
		/// The returned frame must be disposed exactly once to return its buffer.
		/// </summary>
		public PooledFrame Rent(
			int minBytes,
			int width,
			int height,
			PixelFormat format,
			int strideBytes,
			long ptsTicks,
			TimeBase timeBase)
		{
			PooledFrame frame;

			lock (gate)
			{
				frame = frameCache.Count > 0
					? frameCache.Pop()
					: new PooledFrame(this);
			}

			byte[] buffer = ArrayPool<byte>.Shared.Rent(minBytes);

			frame.Rent(
				buffer,
				minBytes, // visible length defaults to requested; FillFrom can shrink it
				width,
				height,
				format,
				strideBytes,
				ptsTicks,
				timeBase);

			return frame;
		}

		/// <summary>
		/// Recycles a disposed frame: returns its buffer to the shared array pool and
		/// the frame object to the cache for reuse. Called by <see cref="PooledFrame.Dispose"/>.
		/// </summary>
		internal void Recycle(PooledFrame frame, byte[] buffer)
		{
			if (buffer != null)
			{
				ArrayPool<byte>.Shared.Return(buffer, clearArray: false);
			}

			lock (gate)
			{
				frameCache.Push(frame);
			}
		}
	}
}
