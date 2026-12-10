using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// An async pool of reusable instances of <typeparamref name="T"/>.
	/// Async variant of <see cref="IPool{T}"/>. Every method carries an
	/// <see cref="AsyncExecutionContext"/> "async tail" whose
	/// <see cref="AsyncExecutionContext.CancellationToken"/> is honoured in
	/// allocation loops and in the <c>WAIT</c> drain policy.
	/// </summary>
	/// <typeparam name="T">The type of the pooled element.</typeparam>
	public interface IAsyncPool<T>
	{
		/// <summary>
		/// Retrieves an available element. Behaviour when none is available is
		/// defined by the pool's drain policy (grow / throw / recycle / wait).
		/// </summary>
		/// <param name="asyncContext">Async execution context (cancellation, progress).</param>
		/// <returns>An available element.</returns>
		Task<T> Pop(
			AsyncExecutionContext asyncContext);

		/// <summary>
		/// Retrieves an available element, passing pop arguments that the pool and
		/// its decorators may act on. Arguments the pool cannot honour are reported
		/// via the logger, never silently dropped.
		/// </summary>
		/// <param name="args">Pop arguments. May be null or empty.</param>
		/// <param name="asyncContext">Async execution context (cancellation, progress).</param>
		/// <returns>An available element.</returns>
		Task<T> Pop(
			IPoolPopArgument[] args,
			AsyncExecutionContext asyncContext);

		/// <summary>
		/// Attempts to retrieve an available element without throwing and without
		/// growing. Equivalent to a drain policy of <c>TRY_POP</c> for this call.
		/// </summary>
		/// <param name="asyncContext">Async execution context (cancellation, progress).</param>
		/// <returns>
		/// A tuple of <c>Success</c> (true if an element was retrieved) and
		/// <c>Value</c> (the retrieved element, or default if none).
		/// </returns>
		Task<(bool Success, T Value)> TryPop(
			AsyncExecutionContext asyncContext);

		/// <summary>
		/// Returns an element to the pool.
		/// </summary>
		/// <param name="element">The element to return.</param>
		/// <param name="asyncContext">Async execution context (cancellation, progress).</param>
		Task Push(
			T element,
			AsyncExecutionContext asyncContext);
	}
}
