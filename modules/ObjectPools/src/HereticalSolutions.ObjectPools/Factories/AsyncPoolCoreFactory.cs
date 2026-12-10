using HereticalSolutions.Allocations.Async;
using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools.Factories
{
	/// <summary>
	/// Builds async pool cores.
	/// </summary>
	public sealed class AsyncPoolCoreFactory
		: IAsyncPoolCoreFactory
	{
		/// <inheritdoc/>
		public IAsyncPool<T> Build<T>(
			IPoolStorage<T> storage,
			PoolPolicy policy,
			IAsyncAllocationContext<T> allocationContext,
			ISyncStrategy sync,
			ILogger logger)
		{
			return new AsyncPoolCore<T>(
				storage,
				policy,
				allocationContext,
				sync,
				logger);
		}
	}
}
