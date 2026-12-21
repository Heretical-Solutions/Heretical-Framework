using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// A thread-safe producer/consumer queue of <see cref="InputSourceEvent"/>s.
	/// One producer thread (the input thread) enqueues via <see cref="Enqueue"/>;
	/// the main thread drains via <see cref="Drain"/>. Uses a lock — events are
	/// blittable structs and contention is one-producer/one-consumer, so a
	/// monitor is simpler and fast enough here (no steady-state allocation).
	/// </summary>
	public sealed class ConcurrentEventQueue
	{
		private readonly object gate = new object();

		private InputSourceEvent[] buffer;

		private int head;

		private int tail;

		private int count;

		public ConcurrentEventQueue(int capacity = 1024)
		{
			buffer = new InputSourceEvent[Math.Max(16, capacity)];

			head = 0;

			tail = 0;

			count = 0;
		}

		/// <summary>Approximate queued count (snapshot under lock).</summary>
		public int Count
		{
			get
			{
				lock (gate)
				{
					return count;
				}
			}
		}

		/// <summary>Enqueues an event (producer/input thread). Grows if full.</summary>
		public void Enqueue(in InputSourceEvent evt)
		{
			lock (gate)
			{
				if (count == buffer.Length)
				{
					Grow();
				}

				buffer[tail] = evt;

				tail = (tail + 1) % buffer.Length;

				count++;
			}
		}

		/// <summary>
		/// Drains up to <paramref name="destination"/>.Length events into the
		/// span (consumer/main thread). Returns the number written.
		/// </summary>
		public int Drain(Span<InputSourceEvent> destination)
		{
			lock (gate)
			{
				int written = 0;

				while (count > 0
					&& written < destination.Length)
				{
					destination[written++] = buffer[head];

					head = (head + 1) % buffer.Length;

					count--;
				}

				return written;
			}
		}

		/// <summary>Removes all events.</summary>
		public void Clear()
		{
			lock (gate)
			{
				head = 0;

				tail = 0;

				count = 0;
			}
		}

		private void Grow()
		{
			int newCapacity = buffer.Length * 2;

			var newBuffer = new InputSourceEvent[newCapacity];

			// Copy in FIFO order starting at head.

			for (int i = 0; i < count; i++)
			{
				newBuffer[i] = buffer[(head + i) % buffer.Length];
			}

			buffer = newBuffer;

			head = 0;

			tail = count;
		}
	}
}
