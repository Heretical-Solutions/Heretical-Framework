namespace HereticalSolutions.ObjectPools.Factories
{
	/// <summary>
	/// Concrete <see cref="ILeasePoolFactories"/> bundle.
	/// </summary>
	public sealed class LeasePoolFactories
		: ILeasePoolFactories
	{
		/// <summary>A shared instance (all members stateless).</summary>
		public static readonly LeasePoolFactories Instance =
			new LeasePoolFactories();

		private LeasePoolFactories()
		{
			Lease = PoolLeaseFactory.Instance;
		}

		/// <inheritdoc/>
		public IPoolLeaseFactory Lease { get; }
	}
}
