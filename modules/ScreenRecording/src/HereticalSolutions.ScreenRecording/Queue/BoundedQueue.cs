using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// What to do when the bounded queue is full and a producer offers a new item.
	/// </summary>
	public enum BoundedQueueOverflowPolicy
	{
		/// <summary>Drop the NEWEST incoming item (keep what's queued). Default.</summary>
		DropNewest,

		/// <summary>Drop the OLDEST queued item to make room for the new one.</summary>
		DropOldest,
	}

	/// <summary>
	/// A bounded, single-consumer FIFO hand-off between a producer (a capture
	/// callback) and a consumer (the encode loop). The bound makes backpressure
	/// explicit; the overflow policy + counters make quality loss observable
	/// instead of silent unbounded growth.
	///
	/// Implemented on a plain <see cref="Queue{T}"/> + <see cref="SemaphoreSlim"/>
	/// (both always available in Unity) — no external threading package required.
	///
	/// <typeparamref name="T"/> is a pooled, disposable item (e.g.
	/// <see cref="IVideoFrame"/>). Dropped items are disposed so their buffers
	/// return to the pool; remaining items are disposed when the queue drains.
	/// Thread-safe. Not static.
	/// </summary>
	public sealed class BoundedQueue<T>
		: IDisposable where T : class, IDisposable
	{
		private readonly object gate = new object();
		private readonly Queue<T> queue;
		private readonly int capacity;
		private readonly BoundedQueueOverflowPolicy overflowPolicy;
		private readonly Action onDropped;
		private readonly Action<int> onCountChanged;
		private readonly SemaphoreSlim available = new SemaphoreSlim(0);

		private int dropped;
		private bool completed;

		public BoundedQueue(
			int capacity,
			BoundedQueueOverflowPolicy overflowPolicy = BoundedQueueOverflowPolicy.DropNewest,
			Action onDropped = null,
			Action<int> onCountChanged = null)
		{
			if (capacity <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(capacity));
			}

			this.capacity = capacity;
			this.overflowPolicy = overflowPolicy;
			this.onDropped = onDropped;
			this.onCountChanged = onCountChanged;

			queue = new Queue<T>(capacity);
		}

		/// <summary>Current number of queued items.</summary>
		public int Count
		{
			get { lock (gate) { return queue.Count; } }
		}

		/// <summary>Total items dropped due to overflow.</summary>
		public int Dropped
		{
			get { return Volatile.Read(ref dropped); }
		}

		/// <summary>Whether <see cref="Complete"/> has been called.</summary>
		public bool IsCompleted
		{
			get { lock (gate) { return completed; } }
		}

		/// <summary>
		/// Returns the item at the FRONT of the queue without removing it, or null if
		/// empty. The caller must NOT dispose the peeked item — it remains owned by the
		/// queue.
		/// </summary>
		public bool TryPeekFront(out T item)
		{
			lock (gate)
			{
				if (queue.Count > 0)
				{
					item = queue.Peek();
					return true;
				}

				item = null;
				return false;
			}
		}

		/// <summary>
		/// Dequeues the front item without blocking, or returns false if empty. Safe for
		/// the encode loop (no ValueTask/await, so it can't stall on a sync context).
		/// </summary>
		public bool TryDequeue(out T item)
		{
			lock (gate)
			{
				if (queue.Count > 0)
				{
					item = queue.Dequeue();
					onCountChanged?.Invoke(queue.Count);
					return true;
				}

				item = null;
				return false;
			}
		}

		/// <summary>
		/// Offers an item. If the queue is full, applies the overflow policy:
		/// <see cref="BoundedQueueOverflowPolicy.DropNewest"/> disposes
		/// <paramref name="item"/> and returns false; <see cref="BoundedQueueOverflowPolicy.DropOldest"/>
		/// evicts + disposes the oldest queued item and enqueues the new one.
		/// Ownership of <paramref name="item"/> always transfers to this call.
		/// Returns true if the item was enqueued.
		/// </summary>
		public bool TryWrite(T item)
		{
			if (item == null)
			{
				return false;
			}

			T evicted = null;
			bool enqueued = false;

			lock (gate)
			{
				if (completed)
				{
					// No more writes accepted; dispose the incoming item.
					enqueued = false;
				}
				else if (queue.Count < capacity)
				{
					queue.Enqueue(item);
					enqueued = true;
				}
				else if (overflowPolicy == BoundedQueueOverflowPolicy.DropOldest)
				{
					evicted = queue.Dequeue();
					queue.Enqueue(item);
					enqueued = true;
					Interlocked.Increment(ref dropped);
				}
				else // DropNewest
				{
					enqueued = false;
					Interlocked.Increment(ref dropped);
				}
			}

			// Dispose + notify outside the lock.
			evicted?.Dispose();
			if (evicted != null)
			{
				onDropped?.Invoke();
			}

			if (enqueued)
			{
				available.Release();
				onCountChanged?.Invoke(Count);
			}
			else
			{
				// DropNewest (or completed): the incoming item is dropped.
				item.Dispose();
				onDropped?.Invoke();
			}

			return enqueued;
		}

		/// <summary>
		/// Reads the next item, waiting asynchronously until one is available or
		/// the queue completes and drains. Returns false when completed and empty.
		/// </summary>
		public async ValueTask<(bool HasItem, T Item)> ReadAsync(CancellationToken ct)
		{
			while (true)
			{
				// Fast path: item already queued.
				lock (gate)
				{
					if (queue.Count > 0)
					{
						T item = queue.Dequeue();
						onCountChanged?.Invoke(queue.Count);
						return (true, item);
					}

					if (completed)
					{
						return (false, null);
					}
				}

				// Wait for a producer signal or completion.
				await available.WaitAsync(ct).ConfigureAwait(false);
			}
		}

		/// <summary>
		/// Marks the queue complete (no more writes), drains + disposes remaining
		/// items, and wakes any waiting reader so it can observe completion.
		/// </summary>
		public void Complete()
		{
			List<T> toDispose = null;

			lock (gate)
			{
				if (completed)
				{
					return;
				}

				completed = true;

				if (queue.Count > 0)
				{
					toDispose = new List<T>(queue);
					queue.Clear();
				}

				onCountChanged?.Invoke(0);
			}

			if (toDispose != null)
			{
				foreach (T item in toDispose)
				{
					item.Dispose();
				}
			}

			// Wake the consumer so it sees completion.
			available.Release();
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			Complete();
			available.Dispose();
		}
	}
}
