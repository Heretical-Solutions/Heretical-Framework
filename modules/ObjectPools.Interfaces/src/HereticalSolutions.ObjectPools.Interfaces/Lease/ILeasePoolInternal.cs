using HereticalSolutions.Allocations;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Internal surface of a lease pool, used by its factories and builder. Not
	/// intended for consumers.
	/// </summary>
	/// <typeparam name="T">The type of the pooled value.</typeparam>
	public interface ILeasePoolInternal<T>
	{
		/// <summary>
		/// The allocation context used to create new leases (wrappers).
		/// </summary>
		IAllocationContext<IPoolLease<T>> LeaseAllocationContext { get; }

		/// <summary>
		/// The allocation context used to create new values.
		/// </summary>
		IAllocationContext<T> ValueAllocationContext { get; }
	}
}
