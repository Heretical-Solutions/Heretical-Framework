namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Bundle of factories for building base (non-lease) pool cores and their
	/// storage strategies. Grouped so a consumer injects one bundle rather than
	/// many individual factories.
	/// </summary>
	public interface IPoolCoreFactories
	{
		/// <summary>Builds a storage strategy of the requested kind.</summary>
		IPoolStorageFactory Storage { get; }

		/// <summary>Builds sync pool cores over a storage strategy.</summary>
		IPoolCoreFactory Core { get; }

		/// <summary>Builds async pool cores over a storage strategy.</summary>
		IAsyncPoolCoreFactory AsyncCore { get; }
	}
}
