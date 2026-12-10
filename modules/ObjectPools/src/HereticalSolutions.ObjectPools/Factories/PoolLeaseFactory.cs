using HereticalSolutions.Metadata;

namespace HereticalSolutions.ObjectPools.Factories
{
	/// <summary>
	/// Builds pool leases of the kind appropriate to the storage strategy.
	/// Stateless; metadata is supplied by the caller (the builder creates it from
	/// the registered metadata descriptors).
	/// </summary>
	public sealed class PoolLeaseFactory
		: IPoolLeaseFactory
	{
		/// <summary>A shared instance (stateless).</summary>
		public static readonly PoolLeaseFactory Instance = new PoolLeaseFactory();

		private PoolLeaseFactory()
		{
		}

		/// <inheritdoc/>
		public IPoolLease<T> Build<T>(
			EPoolStorageKind kind,
			IMetadata metadata)
		{
			switch (kind)
			{
				case EPoolStorageKind.PACKED_ARRAY:
					return new PoolLeaseWithArrayIndex<T>(metadata);

				case EPoolStorageKind.LINKED_LIST:
					return new PoolLeaseWithLinkedListLink<T>(metadata);

				case EPoolStorageKind.STACK:
				case EPoolStorageKind.QUEUE:
				default:
					return new PoolLease<T>(metadata);
			}
		}

		/// <inheritdoc/>
		public IAsyncPoolLease<T> BuildAsync<T>(
			EPoolStorageKind kind,
			IMetadata metadata)
		{
			switch (kind)
			{
				case EPoolStorageKind.PACKED_ARRAY:
					return new AsyncPoolLeaseWithArrayIndex<T>(metadata);

				case EPoolStorageKind.LINKED_LIST:
					return new AsyncPoolLeaseWithLinkedListLink<T>(metadata);

				case EPoolStorageKind.STACK:
				case EPoolStorageKind.QUEUE:
				default:
					return new AsyncPoolLease<T>(metadata);
			}
		}
	}
}
