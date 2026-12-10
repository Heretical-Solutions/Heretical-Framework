using HereticalSolutions.Allocations.Async;
using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Builds async pool cores over a storage strategy.
	/// </summary>
	public interface IAsyncPoolCoreFactory
	{
		/// <summary>
		/// Builds an async pool core.
		/// </summary>
		/// <typeparam name="T">The element type.</typeparam>
		/// <param name="storage">The storage strategy.</param>
		/// <param name="policy">The lifecycle policy.</param>
		/// <param name="allocationContext">How to allocate new elements.</param>
		/// <param name="sync">The synchronization strategy.</param>
		/// <param name="logger">Logger for validation and unhandled-argument warnings.</param>
		IAsyncPool<T> Build<T>(
			IPoolStorage<T> storage,
			PoolPolicy policy,
			IAsyncAllocationContext<T> allocationContext,
			ISyncStrategy sync,
			ILogger logger);
	}
}
