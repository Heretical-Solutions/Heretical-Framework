using System;
using System.Runtime.InteropServices;

namespace HereticalSolutions.VideoPlayer.Internal
{
	/// <summary>
	/// Pinned RGBA frame ring. Decode callbacks write into the oldest free
	/// buffer; readers copy out of the newest complete one. Latest-wins
	/// handoff via a locked latest-index; per-buffer locks guard copies.
	///
	/// Owned by the decode backend (LibVLC writes through
	/// <see cref="GetBufferPointer"/> in the lock callback). No managed
	/// allocation after construction; safe to touch from VLC callback threads
	/// (no LINQ, no logging inside lock/unlock paths).
	/// </summary>
	public sealed class FrameRingBuffer
		: IDisposable
	{
		private readonly byte[][] buffers;

		private readonly GCHandle[] pins;

		private readonly object[] bufferLocks;

		private readonly bool[] filled;

		private int latestIndex = -1;

		private readonly object latestLock = new object();

		private bool disposed;

		public FrameRingBuffer(
			int bufferCount,
			int width,
			int height)
		{
			if (bufferCount < 2)
				throw new ArgumentOutOfRangeException(nameof(bufferCount), "Ring needs at least 2 buffers");

			Width = width;
			Height = height;
			StrideBytes = width * 4; // RGBA32

			BufferSize = StrideBytes * height;

			buffers = new byte[bufferCount][];

			pins = new GCHandle[bufferCount];

			bufferLocks = new object[bufferCount];

			filled = new bool[bufferCount];

			for (int i = 0; i < bufferCount; i++)
			{
				buffers[i] = new byte[BufferSize];

				pins[i] = GCHandle.Alloc(buffers[i], GCHandleType.Pinned);

				bufferLocks[i] = new object();
			}
		}

		public int Width { get; }

		public int Height { get; }

		public int StrideBytes { get; }

		public int BufferSize { get; }

		public int BufferCount => buffers.Length;

		/// <summary>
		/// Acquires the oldest free buffer for the decoder to write into.
		/// Falls back to stealing the one after latest when all are busy
		/// (decoder outpaces the reader) — the reader simply gets a newer frame.
		/// </summary>
		public int AcquireWriteBuffer()
		{
			int latest = VolatileReadLatest();

			for (int i = 0; i < buffers.Length; i++)
			{
				int candidate = (latest + 1 + i) % buffers.Length;

				if (candidate == latest)
					continue;

				if (!filled[candidate])
					return candidate;
			}

			return (latest + 1) % buffers.Length;
		}

		/// <summary>Stable pinned pointer for the native decoder callback.</summary>
		public IntPtr GetBufferPointer(int index)
		{
			return pins[index].AddrOfPinnedObject();
		}

		/// <summary>Direct write access to a ring buffer (managed fallback path).</summary>
		public byte[] GetBuffer(int index)
		{
			return buffers[index];
		}

		public object GetBufferLock(int index)
		{
			return bufferLocks[index];
		}

		/// <summary>Marks a buffer complete and publishes it as the latest frame.</summary>
		public void Publish(int index)
		{
			filled[index] = true;

			lock (latestLock)
			{
				latestIndex = index;
			}
		}

		/// <summary>
		/// Copies the newest complete frame into <paramref name="destination"/>.
		/// Returns false when no frame has been published or the span is too small.
		/// </summary>
		public bool TryCopyLatest(Span<byte> destination)
		{
			int latest = VolatileReadLatest();

			if (latest < 0 || !filled[latest])
				return false;

			if (destination.Length < BufferSize)
				return false;

			lock (bufferLocks[latest])
			{
				buffers[latest].AsSpan(0, BufferSize).CopyTo(destination);
			}

			return true;
		}

		/// <summary>Total byte occupancy of the ring (capacity, not fill level).</summary>
		public long BufferBytes => (long)BufferSize * buffers.Length;

		/// <summary>True when at least one complete frame has been published.</summary>
		public bool HasLatest
		{
			get
			{
				int latest = VolatileReadLatest();

				return latest >= 0 && filled[latest];
			}
		}

		/// <summary>Marks every buffer unfilled (retirement — stale frames no longer readable).</summary>
		public void ClearFilled()
		{
			for (int i = 0; i < filled.Length; i++)
				filled[i] = false;

			lock (latestLock)
			{
				latestIndex = -1;
			}
		}

		public void Dispose()
		{
			if (disposed)
				return;

			disposed = true;

			for (int i = 0; i < pins.Length; i++)
			{
				if (pins[i].IsAllocated)
					pins[i].Free();
			}
		}

		private int VolatileReadLatest()
		{
			lock (latestLock)
			{
				return latestIndex;
			}
		}
	}
}
