using HereticalSolutions.Allocations.Async;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Internal surface of an async lease pool, used by its factories and builder.
	/// Not intended for consumers.
	/// </summary>
	/// <typeparam name="T">The type of the pooled value.</typeparam>
	public interface IAsyncLeasePoolInternal<T>
	{
		/// <summary>
		/// The allocation context used to create new leases (wrappers).
		/// </summary>
		IAsyncAllocationContext<IAsyncPoolLease<T>> LeaseAllocationContext { get; }

		/// <summary>
		/// The allocation context used to create new values.
		/// </summary>
		IAsyncAllocationContext<T> ValueAllocationContext { get; }
	}
}
