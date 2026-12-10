using System.Buffers;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Thin wrapper over <see cref="ArrayPool{T}.Shared"/> (spec §9).
	/// One rent per active channel keeps steady-state managed memory at
	/// MaxChannels × IoBufferSize, independent of chunk and file size.
	/// </summary>
	public sealed class BufferPool
	{
		private readonly ArrayPool<byte> pool;

		/// <summary>Wraps <see cref="ArrayPool{T}.Shared"/>.</summary>
		public BufferPool()
			: this(ArrayPool<byte>.Shared)
		{
		}

		/// <summary>Wraps the given pool (testability seam).</summary>
		public BufferPool(ArrayPool<byte> pool)
		{
			this.pool = pool;
		}

		/// <summary>
		/// Rents a buffer of at least <paramref name="minimumLength"/> bytes.
		/// The returned buffer may be larger.
		/// </summary>
		public byte[] Rent(int minimumLength)
		{
			return pool.Rent(minimumLength);
		}

		/// <summary>Returns a buffer previously rented from this pool.</summary>
		public void Return(byte[] buffer)
		{
			if (buffer != null)
				pool.Return(buffer);
		}
	}
}
