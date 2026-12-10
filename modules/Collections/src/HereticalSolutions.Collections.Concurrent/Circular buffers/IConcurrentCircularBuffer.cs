namespace HereticalSolutions.Collections.Concurrent
{
	/// <summary>
	/// Multi-producer multi-consumer bounded ring buffer.
	/// </summary>
	/// <remarks>
	/// Per-producer FIFO; across producers, order interleaves under
	/// contention. Try-style operations return false immediately when the
	/// buffer is full or empty; contention is resolved by lock-free retry,
	/// not by waiting. Consumed slots are cleared.
	/// <see cref="Count"/>/<see cref="Head"/>/<see cref="Tail"/> are
	/// advisory under concurrency.
	/// </remarks>
	/// <typeparam name="T">Element type.</typeparam>
	public interface IConcurrentCircularBuffer<T>
	{
		/// <summary>
		/// Fixed slot count (set at construction).
		/// </summary>
		int Capacity { get; }

		/// <summary>
		/// Advisory element count (cursors move independently under
		/// concurrency — do not branch critical logic on exact counts).
		/// </summary>
		int Count { get; }

		/// <summary>
		/// Advisory consume cursor (monotonic, never resets).
		/// </summary>
		long Head { get; }

		/// <summary>
		/// Advisory produce cursor (monotonic, never resets).
		/// </summary>
		long Tail { get; }

		/// <summary>
		/// Appends an element at the tail (thread-safe).
		/// </summary>
		/// <returns>
		/// False when the buffer is full — retry / drop / wait is the
		/// caller's policy.
		/// </returns>
		bool TryProduce(
			T item);

		/// <summary>
		/// Removes the oldest unconsumed element (thread-safe). The
		/// vacated slot is cleared, so consumed references are not
		/// retained.
		/// </summary>
		/// <returns>
		/// False when the buffer is empty.
		/// </returns>
		bool TryConsume(
			out T item);
	}
}
