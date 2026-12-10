namespace HereticalSolutions.ObjectPools.Factories
{
	/// <summary>
	/// Builds storage strategies.
	/// </summary>
	public sealed class PoolStorageFactory
		: IPoolStorageFactory
	{
		/// <inheritdoc/>
		public IPoolStorage<T> Build<T>(
			EPoolStorageKind kind,
			int initialCapacity)
		{
			switch (kind)
			{
				case EPoolStorageKind.STACK:
					return new StackStorage<T>(initialCapacity);

				case EPoolStorageKind.QUEUE:
					return new QueueStorage<T>(initialCapacity);

				case EPoolStorageKind.LINKED_LIST:
					return new LinkedListStorage<T>(initialCapacity);

				case EPoolStorageKind.PACKED_ARRAY:
					return new PackedArrayStorage<T>(initialCapacity);

				default:
					throw new PoolException(
						$"PoolStorageFactory: unknown storage kind '{kind}'.");
			}
		}
	}
}
