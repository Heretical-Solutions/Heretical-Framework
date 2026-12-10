using HereticalSolutions.Allocations;
using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools.Factories
{
	/// <summary>
	/// Builds sync lease pool cores.
	/// </summary>
	public sealed class LeasePoolFactory
	{
		/// <summary>A shared instance (stateless).</summary>
		public static readonly LeasePoolFactory Instance = new LeasePoolFactory();

		private LeasePoolFactory()
		{
		}

		/// <summary>
		/// Builds a sync lease pool core over the given lease storage.
		/// </summary>
		public LeasePoolCore<T> Build<T>(
			IPoolStorage<IPoolLease<T>> leaseStorage,
			PoolPolicy policy,
			IAllocationContext<IPoolLease<T>> leaseAllocationContext,
			IAllocationContext<T> valueAllocationContext,
			ISyncStrategy sync,
			ILogger logger)
		{
			var innerPool = new PoolCore<IPoolLease<T>>(
				leaseStorage,
				policy,
				leaseAllocationContext,
				sync,
				logger);

			return new LeasePoolCore<T>(
				innerPool,
				policy,
				leaseAllocationContext,
				valueAllocationContext,
				sync,
				logger);
		}
	}
}
