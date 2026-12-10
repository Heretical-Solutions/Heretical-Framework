using HereticalSolutions.Logging;
using HereticalSolutions.Repositories;
using HereticalSolutions.UUID.Generation;
using HereticalSolutions.UUID.Mapping;

namespace HereticalSolutions.ObjectPools.Decorators.Address.Factories
{
	/// <summary>
	/// Builds address routers.
	/// </summary>
	public sealed class AddressDecoratorPoolFactory
	{
		/// <summary>A shared instance (stateless).</summary>
		public static readonly AddressDecoratorPoolFactory Instance =
			new AddressDecoratorPoolFactory();

		private AddressDecoratorPoolFactory()
		{
		}

		/// <summary>Builds an address router over the given child-pool repository.</summary>
		public AddressDecoratorLeasePool<TUUID, T> BuildAddressDecoratorLeasePool<TUUID, T>(
			IRepository<TUUID, ILeasePool<T>> childPools,
			IUUIDRegistry<TUUID> uuidRegistry,
			IUUIDAllocationController<TUUID> uuidAllocationController,
			ILogger logger)
			where TUUID : struct
			=> new AddressDecoratorLeasePool<TUUID, T>(
				childPools,
				uuidRegistry,
				uuidAllocationController,
				logger);
	}
}
