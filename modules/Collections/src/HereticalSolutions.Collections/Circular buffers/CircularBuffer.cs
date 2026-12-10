namespace HereticalSolutions.Collections
{
	/// <summary>
	/// Bounded single-threaded ring buffer over a caller-supplied array.
	/// Fixed capacity — no growth: produce/consume produce no GC
	/// allocations past construction. Vacated slots are cleared so consumed
	/// references are not retained.
	/// </summary>
	/// <typeparam name="T">Element type.</typeparam>
	public class CircularBuffer<T>
		: ICircularBuffer<T>
	{
		private readonly T[] buffer;

		private int head;

		private int tail;

		private int count;

		public CircularBuffer(
			T[] buffer)
		{
			this.buffer = buffer;

			head = 0;

			tail = 0;

			count = 0;
		}

		#region ICircularBuffer

		/// <inheritdoc/>
		public int Capacity => buffer.Length;

		/// <inheritdoc/>
		public int Count => count;

		/// <inheritdoc/>
		public bool TryProduce(
			T item)
		{
			if (count == buffer.Length)
			{
				return false;
			}

			buffer[tail] = item;

			tail = (tail + 1) % buffer.Length;

			count++;

			return true;
		}

		/// <inheritdoc/>
		public bool TryConsume(
			out T item)
		{
			if (count == 0)
			{
				item = default;

				return false;
			}

			item = buffer[head];

			buffer[head] = default;

			head = (head + 1) % buffer.Length;

			count--;

			return true;
		}

		#endregion
	}
}
