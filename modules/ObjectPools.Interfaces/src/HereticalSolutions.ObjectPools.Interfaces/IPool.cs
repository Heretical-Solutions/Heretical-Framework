namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// A pool of reusable instances of <typeparamref name="T"/>.
	/// Implementations retrieve an available element via <see cref="Pop()"/> and
	/// accept returned elements via <see cref="Push(T)"/>. Behaviour on an empty
	/// pool (grow, throw, recycle, wait) is governed by the pool's
	/// <c>PoolPolicy</c>, not hardcoded.
	/// </summary>
	/// <typeparam name="T">The type of the pooled element.</typeparam>
	public interface IPool<T>
	{
		/// <summary>
		/// Retrieves an available element. Behaviour when none is available is
		/// defined by the pool's drain policy (grow / throw / recycle).
		/// </summary>
		/// <returns>An available element.</returns>
		/// <exception cref="PoolExhaustedException">
		/// Thrown when the drain policy is <c>THROW</c> (or <c>TRY_POP</c> reached
		/// via this throwing overload) and no element is available.
		/// </exception>
		T Pop();

		/// <summary>
		/// Retrieves an available element, passing pop arguments that the pool and
		/// its decorators may act on (e.g. duration, variant, address). Arguments
		/// the pool cannot honour are reported via the logger, never silently
		/// dropped.
		/// </summary>
		/// <param name="args">Pop arguments. May be null or empty.</param>
		/// <returns>An available element.</returns>
		T Pop(
			IPoolPopArgument[] args);

		/// <summary>
		/// Attempts to retrieve an available element without throwing and without
		/// growing. Equivalent to a drain policy of <c>TRY_POP</c> for this call.
		/// </summary>
		/// <param name="element">The retrieved element, or default if none.</param>
		/// <returns>True if an element was retrieved; otherwise false.</returns>
		bool TryPop(
			out T element);

		/// <summary>
		/// Returns an element to the pool.
		/// </summary>
		/// <param name="element">The element to return.</param>
		/// <exception cref="ForeignElementException">
		/// Thrown when the element does not belong to this pool.
		/// </exception>
		/// <exception cref="DoublePushException">
		/// Thrown when the element is already in the pool (lease pools).
		/// </exception>
		void Push(
			T element);
	}
}
