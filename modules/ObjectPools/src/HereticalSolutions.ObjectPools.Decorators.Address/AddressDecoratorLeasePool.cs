using HereticalSolutions.Logging;
using HereticalSolutions.Repositories;
using HereticalSolutions.UUID.Generation;
using HereticalSolutions.UUID.Mapping;

namespace HereticalSolutions.ObjectPools.Decorators.Address
{
	/// <summary>
	/// A router over child lease pools addressed by string paths resolved to UUIDs.
	/// Pop routes by <see cref="AddressArgument{TUUID}"/>; push routes by the lease's
	/// <see cref="IContainsAddress{TUUID}"/> metadata. Supports runtime registration
	/// and removal of addressed child pools.
	/// </summary>
	/// <typeparam name="TUUID">The UUID type.</typeparam>
	/// <typeparam name="T">The value type.</typeparam>
	public sealed class AddressDecoratorLeasePool<TUUID, T>
		: CompositePoolRouter<TUUID, T>
		where TUUID : struct
	{
		private readonly IUUIDRegistry<TUUID> uuidRegistry;

		private readonly IUUIDAllocationController<TUUID> uuidAllocationController;

		public AddressDecoratorLeasePool(
			IRepository<TUUID, ILeasePool<T>> childPools,
			IUUIDRegistry<TUUID> uuidRegistry,
			IUUIDAllocationController<TUUID> uuidAllocationController,
			ILogger logger)
			: base(childPools, logger)
		{
			this.uuidRegistry = uuidRegistry;
			this.uuidAllocationController = uuidAllocationController;
		}

		/// <inheritdoc/>
		protected override TUUID SelectKey(
			IPoolPopArgument[] args)
		{
			if (args == null || !args.TryGet<AddressArgument<TUUID>>(out var addressArgument))
			{
				throw new PoolException(
					$"AddressDecoratorLeasePool<{typeof(TUUID).Name}, {typeof(T).Name}>.Pop: an AddressArgument is required to route the pop.");
			}

			// Resolve UUID from the address string if not supplied directly.
			if (Equals(addressArgument.UUID, default(TUUID)))
			{
				if (uuidRegistry.TryGetUUIDByPath(addressArgument.FullAddress, out var resolved))
				{
					addressArgument.UUID = resolved;

					return resolved;
				}

				throw new PoolException(
					$"AddressDecoratorLeasePool<{typeof(TUUID).Name}, {typeof(T).Name}>.Pop: address '{addressArgument.FullAddress}' is not registered.");
			}

			return addressArgument.UUID;
		}

		/// <inheritdoc/>
		protected override TUUID ExtractKeyFromLease(
			IPoolLease<T> lease)
		{
			if (lease != null
				&& lease.Metadata != null
				&& lease.Metadata.TryGet<IContainsAddress<TUUID>>(out var addressMetadata))
			{
				// Resolve and cache the UUID from the address string if needed.
				if (Equals(addressMetadata.UUID, default(TUUID))
					&& !string.IsNullOrEmpty(addressMetadata.FullAddress)
					&& uuidRegistry.TryGetUUIDByPath(addressMetadata.FullAddress, out var resolved)
					&& addressMetadata is AddressMetadata<TUUID> concrete)
				{
					concrete.UUID = resolved;
				}

				return addressMetadata.UUID;
			}

			logger?.LogError(
				$"AddressDecoratorLeasePool<{typeof(TUUID).Name}, {typeof(T).Name}>.Push: lease has no IContainsAddress metadata.");

			throw new ForeignElementException(
				$"AddressDecoratorLeasePool<{typeof(TUUID).Name}, {typeof(T).Name}>: lease has no IContainsAddress metadata.");
		}

		/// <inheritdoc/>
		protected override void StampMetadata(
			IPoolLease<T> lease,
			TUUID key)
		{
			if (lease != null
				&& lease.Metadata != null
				&& lease.Metadata.TryGet<IContainsAddress<TUUID>>(out var addressMetadata)
				&& addressMetadata is AddressMetadata<TUUID> concrete)
			{
				concrete.UUID = key;

				if (string.IsNullOrEmpty(concrete.FullAddress)
					&& uuidRegistry.TryGetPathByUUID(key, out var path))
				{
					concrete.FullAddress = path;
				}
			}
		}

		/// <summary>
		/// Registers a child pool under an address, allocating a UUID and registering
		/// the address mapping. Rolls back on failure.
		/// </summary>
		public bool AddPool(
			string address,
			ILeasePool<T> pool)
		{
			if (!uuidAllocationController.AllocateUUID(out var uuid))
				return false;

			if (!uuidRegistry.TryAdd(address, uuid))
			{
				uuidAllocationController.FreeUUID(uuid);

				return false;
			}

			if (!childPools.TryAdd(uuid, pool))
			{
				uuidRegistry.TryRemove(uuid);

				uuidAllocationController.FreeUUID(uuid);

				return false;
			}

			return true;
		}

		/// <summary>
		/// Removes the child pool registered under an address, freeing its UUID.
		/// </summary>
		public bool RemovePool(
			string address)
		{
			if (!uuidRegistry.TryGetUUIDByPath(address, out var uuid))
				return false;

			if (!childPools.TryRemove(uuid))
				return false;

			uuidRegistry.TryRemove(uuid);

			uuidAllocationController.FreeUUID(uuid);

			return true;
		}
	}
}
