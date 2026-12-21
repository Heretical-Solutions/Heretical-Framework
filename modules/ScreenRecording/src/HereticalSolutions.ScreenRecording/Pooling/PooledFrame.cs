using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// A pooled <see cref="IVideoFrame"/>. Owns a reference to the pooled pixel
	/// buffer; <see cref="Dispose"/> returns that buffer to its
	/// <see cref="FramePool"/> exactly once. Do not use <see cref="Data"/> after
	/// Dispose.
	/// </summary>
	public sealed class PooledFrame
		: IVideoFrame
	{
		private readonly FramePool pool;

		private byte[] buffer;
		private int length;
		private bool disposed = true; // starts "empty" until Rent fills it

		public int Width { get; private set; }

		public int Height { get; private set; }

		public PixelFormat Format { get; private set; }

		public int StrideBytes { get; private set; }

		public long PtsTicks { get; private set; }

		public TimeBase TimeBase { get; private set; }

		public ReadOnlyMemory<byte> Data
		{
			get
			{
				if (disposed)
				{
					throw new ObjectDisposedException(nameof(PooledFrame));
				}

				return new ReadOnlyMemory<byte>(buffer, 0, length);
			}
		}

		internal PooledFrame(FramePool pool)
		{
			this.pool = pool;
		}

		/// <summary>
		/// Overwrites the presentation timestamp. Used by CFR pacing to restamp a frame
		/// to its output slot time (the frame's capture-time PTS reflects when it was
		/// captured; the output timeline is the slot schedule, kept strictly monotonic).
		/// </summary>
		public void Restamp(long ptsTicks)
		{
			if (disposed)
			{
				throw new ObjectDisposedException(nameof(PooledFrame));
			}

			PtsTicks = ptsTicks;
		}

		internal void Rent(
			byte[] buffer,
			int length,
			int width,
			int height,
			PixelFormat format,
			int strideBytes,
			long ptsTicks,
			TimeBase timeBase)
		{
			this.buffer = buffer;
			this.length = length;
			Width = width;
			Height = height;
			Format = format;
			StrideBytes = strideBytes;
			PtsTicks = ptsTicks;
			TimeBase = timeBase;
			disposed = false;
		}

		/// <summary>
		/// Copies <paramref name="source"/> into the pooled buffer (resizing the
		/// visible length). Used when a capture source writes into a rented frame.
		/// </summary>
		public void FillFrom(ReadOnlySpan<byte> source)
		{
			if (source.Length > buffer.Length)
			{
				throw new ArgumentException("Source is larger than the pooled buffer.", nameof(source));
			}

			source.CopyTo(buffer);
			length = source.Length;
		}

		/// <summary>Returns the buffer and frame to the pool (idempotent).</summary>
		public void Dispose()
		{
			if (disposed)
			{
				return;
			}

			disposed = true;

			byte[] toReturn = buffer;
			buffer = null;
			length = 0;

			pool.Recycle(this, toReturn);
		}
	}
}
