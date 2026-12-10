using HereticalSolutions.Allocations.Async;
using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools.Factories
{
	/// <summary>
	/// Builds async lease pool cores.
	/// </summary>
	public sealed class AsyncLeasePoolFactory
	{
		/// <summary>A shared instance (stateless).</summary>
		public static readonly AsyncLeasePoolFactory Instance = new AsyncLeasePoolFactory();

		private AsyncLeasePoolFactory()
		{
		}

		/// <summary>
		/// Builds an async lease pool core over the given lease storage.
		/// </summary>
		public AsyncLeasePoolCore<T> Build<T>(
			IPoolStorage<IAsyncPoolLease<T>> leaseStorage,
			PoolPolicy policy,
			IAsyncAllocationContext<IAsyncPoolLease<T>> leaseAllocationContext,
			IAsyncAllocationContext<T> valueAllocationContext,
			ISyncStrategy sync,
			ILogger logger)
		{
			var innerPool = new AsyncPoolCore<IAsyncPoolLease<T>>(
				leaseStorage,
				policy,
				leaseAllocationContext,
				sync,
				logger);

			return new AsyncLeasePoolCore<T>(
				innerPool,
				policy,
				leaseAllocationContext,
				valueAllocationContext,
				sync,
				logger);
		}
	}
}
