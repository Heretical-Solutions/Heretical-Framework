namespace HereticalSolutions.ObjectPools.Factories
{
	/// <summary>
	/// Concrete <see cref="IPoolCoreFactories"/> bundle.
	/// </summary>
	public sealed class PoolCoreFactories
		: IPoolCoreFactories
	{
		/// <summary>A shared instance (all members are stateless).</summary>
		public static readonly PoolCoreFactories Instance =
			new PoolCoreFactories();

		private PoolCoreFactories()
		{
			Storage = new PoolStorageFactory();
			Core = new PoolCoreFactory();
			AsyncCore = new AsyncPoolCoreFactory();
		}

		/// <inheritdoc/>
		public IPoolStorageFactory Storage { get; }

		/// <inheritdoc/>
		public IPoolCoreFactory Core { get; }

		/// <inheritdoc/>
		public IAsyncPoolCoreFactory AsyncCore { get; }
	}
}
