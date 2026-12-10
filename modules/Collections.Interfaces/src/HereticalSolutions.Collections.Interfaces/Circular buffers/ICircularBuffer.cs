namespace HereticalSolutions.Collections
{
	/// <summary>
	/// Bounded single-threaded ring buffer. Fixed capacity — no growth,
	/// ever: <see cref="TryProduce"/> returns false when full and
	/// backpressure (retry / drop / wait) is the caller's policy.
	/// Produces no GC allocations past construction.
	/// </summary>
	/// <typeparam name="T">Element type.</typeparam>
	public interface ICircularBuffer<T>
	{
		/// <summary>
		/// Fixed slot count (set at construction).
		/// </summary>
		int Capacity { get; }

		/// <summary>
		/// Current element count.
		/// </summary>
		int Count { get; }

		/// <summary>
		/// Appends an element at the tail.
		/// </summary>
		/// <returns>False when the buffer is full.</returns>
		bool TryProduce(
			T item);

		/// <summary>
		/// Removes the oldest element (FIFO) from the head. The vacated
		/// slot is cleared, so consumed references are not retained.
		/// </summary>
		/// <returns>False when the buffer is empty.</returns>
		bool TryConsume(
			out T item);
	}
}
