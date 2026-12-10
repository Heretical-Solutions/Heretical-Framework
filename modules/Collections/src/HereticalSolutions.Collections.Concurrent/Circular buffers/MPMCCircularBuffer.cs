using System.Threading;

namespace HereticalSolutions.Collections.Concurrent
{
	/// <summary>
	/// Multi-producer multi-consumer bounded ring buffer.
	/// </summary>
	/// <remarks>
	/// Each slot carries a monotonic <see cref="long"/> sequence number, and
	/// the produce/consume cursors are monotonic <see cref="long"/>s, so they
	/// do not overflow for any practical number of operations.
	///
	/// Protocol: a producer reserves the next position by advancing the tail
	/// cursor with a compare-exchange, and a consumer reserves the oldest
	/// pending position by advancing the head cursor the same way. A position
	/// selects its slot, but the slot is read or written only when the slot's
	/// own sequence number proves it belongs to exactly that generation of the
	/// ring; a winning producer always publishes and a winning consumer always
	/// consumes, so a reservation is never abandoned. Because the per-slot
	/// sequence — not the cursor alone — authorizes a slot, a slot cannot be
	/// reused by a later generation until the generation that holds it has
	/// been consumed, even across a full wrap of the ring.
	///
	/// Semantics: per-producer FIFO (across producers, order interleaves under
	/// contention). Try-style: both operations return false immediately when
	/// the buffer is full or empty (backpressure is the caller's policy);
	/// contention is resolved by lock-free retry rather than by waiting.
	/// Consumed slots are cleared, so consumed references are not retained.
	///
	/// <see cref="Count"/>/<see cref="Head"/>/<see cref="Tail"/> are advisory
	/// under concurrency (cursors move independently; the linearization point
	/// is the per-slot sequence number).
	/// </remarks>
	/// <typeparam name="T">Element type.</typeparam>
	public class MPMCCircularBuffer<T>
		: IConcurrentCircularBuffer<T>
	{
		private readonly T[] buffer;

		// Per-slot sequence number. A slot is free for generation g when its
		// sequence is 2*g, holds generation g's payload when it is 2*g + 1,
		// and is freed for generation g + 1 at 2*(g + 1). The even/odd split
		// keeps the "free" and "published" values distinct for every capacity,
		// including a single slot.
		private readonly long[] sequences;

		private readonly int capacity;

		private long head; // consume cursor (monotonic)

		private long tail; // produce cursor (monotonic)

		public MPMCCircularBuffer(
			T[] buffer)
		{
			this.buffer = buffer;

			// Every slot starts free for generation 0.
			sequences = new long[buffer.Length];

			capacity = buffer.Length;

			head = 0;

			tail = 0;
		}

		#region IConcurrentCircularBuffer

		/// <inheritdoc/>
		public int Capacity => capacity;

		/// <inheritdoc/>
		public int Count
		{
			get
			{
				long produced = Volatile.Read(ref tail);

				long consumed = Volatile.Read(ref head);

				return (int)(produced - consumed);
			}
		}

		/// <inheritdoc/>
		public long Head => Volatile.Read(ref head);

		/// <inheritdoc/>
		public long Tail => Volatile.Read(ref tail);

		/// <inheritdoc/>
		public bool TryProduce(
			T item)
		{
			while (true)
			{
				long position = Volatile.Read(ref tail);

				int slot = (int)(position % capacity);

				long generation = position / capacity;

				// A free slot for this generation carries sequence 2*g.
				long free = generation * 2;

				long sequence = Volatile.Read(ref sequences[slot]);

				if (sequence == free)
				{
					// Reserve the position; only one producer can win it.
					if (Interlocked.CompareExchange(
						ref tail,
						position + 1,
						position)
						!= position)
					{
						// Another producer advanced the cursor — retry.
						continue;
					}

					buffer[slot] = item;

					// Publish the payload for this generation (release).
					Volatile.Write(
						ref sequences[slot],
						free + 1);

					return true;
				}

				if (sequence < free)
				{
					// The slot still holds an earlier generation whose payload
					// has not been consumed: the buffer is full.
					return false;
				}

				// The slot is already ahead of this position (a contender
				// advanced the cursor) — retry with the fresh cursor.
			}
		}

		/// <inheritdoc/>
		public bool TryConsume(
			out T item)
		{
			item = default;

			while (true)
			{
				long position = Volatile.Read(ref head);

				int slot = (int)(position % capacity);

				long generation = position / capacity;

				// A published slot for this generation carries sequence 2*g + 1.
				long ready = generation * 2 + 1;

				long sequence = Volatile.Read(ref sequences[slot]);

				if (sequence == ready)
				{
					// Reserve the position; only one consumer can win it.
					if (Interlocked.CompareExchange(
						ref head,
						position + 1,
						position)
						!= position)
					{
						// Another consumer advanced the cursor — retry.
						continue;
					}

					item = buffer[slot];

					// Clear the slot so the payload is not retained.
					buffer[slot] = default;

					// Free the slot for the next generation (release).
					Volatile.Write(
						ref sequences[slot],
						ready + 1);

					return true;
				}

				if (sequence < ready)
				{
					// The slot carries no payload for this generation: empty.
					return false;
				}

				// The slot is already ahead of this position (a contender
				// advanced the cursor) — retry with the fresh cursor.
			}
		}

		#endregion
	}
}
