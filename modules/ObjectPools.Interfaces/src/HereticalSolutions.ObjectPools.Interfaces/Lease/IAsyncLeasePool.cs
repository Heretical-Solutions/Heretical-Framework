using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Async variant of <see cref="ILeasePool{T}"/>.
	/// </summary>
	/// <typeparam name="T">The type of the pooled value.</typeparam>
	public interface IAsyncLeasePool<T>
		: IAsyncPool<IAsyncPoolLease<T>>
	{
		/// <summary>
		/// Attempts to adopt an externally-created value into a pre-allocated,
		/// value-uninitialized lease. No resize is performed.
		/// </summary>
		/// <param name="externalValue">The externally-created value to adopt.</param>
		/// <param name="asyncContext">Async execution context (cancellation, progress).</param>
		/// <returns>
		/// A tuple of <c>Success</c> and the <c>Lease</c> wrapping the value (if
		/// adoption succeeded).
		/// </returns>
		Task<(bool Success, IAsyncPoolLease<T> Lease)> TryAdopt(
			T externalValue,
			AsyncExecutionContext asyncContext);
	}
}
