using HereticalSolutions.Allocations;
using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools.Factories
{
	/// <summary>
	/// Builds sync pool cores.
	/// </summary>
	public sealed class PoolCoreFactory
		: IPoolCoreFactory
	{
		/// <inheritdoc/>
		public IPool<T> Build<T>(
			IPoolStorage<T> storage,
			PoolPolicy policy,
			IAllocationContext<T> allocationContext,
			ISyncStrategy sync,
			ILogger logger)
		{
			return new PoolCore<T>(
				storage,
				policy,
				allocationContext,
				sync,
				logger);
		}
	}
}
