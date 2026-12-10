using HereticalSolutions.Allocations;
using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Builds sync pool cores over a storage strategy.
	/// </summary>
	public interface IPoolCoreFactory
	{
		/// <summary>
		/// Builds a sync pool core.
		/// </summary>
		/// <typeparam name="T">The element type.</typeparam>
		/// <param name="storage">The storage strategy.</param>
		/// <param name="policy">The lifecycle policy.</param>
		/// <param name="allocationContext">How to allocate new elements.</param>
		/// <param name="sync">The synchronization strategy.</param>
		/// <param name="logger">Logger for validation and unhandled-argument warnings.</param>
		IPool<T> Build<T>(
			IPoolStorage<T> storage,
			PoolPolicy policy,
			IAllocationContext<T> allocationContext,
			ISyncStrategy sync,
			ILogger logger);
	}
}
