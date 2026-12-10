namespace HereticalSolutions.ObjectPools.Decorators.Cleanup.Factories
{
	/// <summary>
	/// Builds cleanup and list-cleanup decorators (all variants).
	/// </summary>
	public sealed class CleanupDecoratorPoolFactory
	{
		/// <summary>A shared instance (stateless).</summary>
		public static readonly CleanupDecoratorPoolFactory Instance =
			new CleanupDecoratorPoolFactory();

		private CleanupDecoratorPoolFactory()
		{
		}

		/// <summary>Builds a sync plain cleanup decorator.</summary>
		public CleanupDecoratorPool<T> BuildCleanupDecoratorPool<T>(
			IPool<T> innerPool)
			=> new CleanupDecoratorPool<T>(innerPool);

		/// <summary>Builds a sync lease cleanup decorator.</summary>
		public CleanupDecoratorLeasePool<T> BuildCleanupDecoratorLeasePool<T>(
			ILeasePool<T> innerPool)
			=> new CleanupDecoratorLeasePool<T>(innerPool);

		/// <summary>Builds an async plain cleanup decorator.</summary>
		public CleanupDecoratorAsyncPool<T> BuildCleanupDecoratorAsyncPool<T>(
			IAsyncPool<T> innerPool)
			=> new CleanupDecoratorAsyncPool<T>(innerPool);

		/// <summary>Builds an async lease cleanup decorator.</summary>
		public CleanupDecoratorAsyncLeasePool<T> BuildCleanupDecoratorAsyncLeasePool<T>(
			IAsyncLeasePool<T> innerPool)
			=> new CleanupDecoratorAsyncLeasePool<T>(innerPool);

		/// <summary>Builds a sync plain list-cleanup decorator.</summary>
		public ListCleanupDecoratorPool<T> BuildListCleanupDecoratorPool<T>(
			IPool<T> innerPool)
			=> new ListCleanupDecoratorPool<T>(innerPool);

		/// <summary>Builds a sync lease list-cleanup decorator.</summary>
		public ListCleanupDecoratorLeasePool<T> BuildListCleanupDecoratorLeasePool<T>(
			ILeasePool<T> innerPool)
			=> new ListCleanupDecoratorLeasePool<T>(innerPool);

		/// <summary>Builds an async plain list-cleanup decorator.</summary>
		public ListCleanupDecoratorAsyncPool<T> BuildListCleanupDecoratorAsyncPool<T>(
			IAsyncPool<T> innerPool)
			=> new ListCleanupDecoratorAsyncPool<T>(innerPool);

		/// <summary>Builds an async lease list-cleanup decorator.</summary>
		public ListCleanupDecoratorAsyncLeasePool<T> BuildListCleanupDecoratorAsyncLeasePool<T>(
			IAsyncLeasePool<T> innerPool)
			=> new ListCleanupDecoratorAsyncLeasePool<T>(innerPool);
	}
}
