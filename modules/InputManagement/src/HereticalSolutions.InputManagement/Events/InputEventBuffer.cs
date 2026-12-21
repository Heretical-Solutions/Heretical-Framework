using System;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Fixed-size scratch buffer the manager drains backend events into.
	/// Allocated once; reused every frame.
	/// </summary>
	public sealed class InputEventBuffer
	{
		/// <summary>Default capacity in events.</summary>
		public const int DEFAULT_CAPACITY = 512;

		private InputSourceEvent[] events;

		public InputEventBuffer(int capacity = DEFAULT_CAPACITY)
		{
			if (capacity <= 0)
			{
				capacity = DEFAULT_CAPACITY;
			}

			events = new InputSourceEvent[capacity];
		}

		/// <summary>Current capacity.</summary>
		public int Capacity => events.Length;

		/// <summary>The writable span for one drain call.</summary>
		public Span<InputSourceEvent> Span => events;

		/// <summary>Indexed read access after a drain (0..count).</summary>
		public ref readonly InputSourceEvent this[int index] => ref events[index];

		/// <summary>
		/// Grows the buffer (setup/overflow path only, never steady-state).
		/// </summary>
		public void EnsureCapacity(int capacity)
		{
			if (capacity <= events.Length)
			{
				return;
			}

			Array.Resize(
				ref events,
				Math.Max(capacity, events.Length * 2));
		}
	}
}
