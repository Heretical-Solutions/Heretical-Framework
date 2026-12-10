namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Bundle of factories for building lease pools and their leases. Grouped so a
	/// consumer injects one bundle rather than many individual factories.
	/// </summary>
	public interface ILeasePoolFactories
	{
		/// <summary>Builds leases (wrappers).</summary>
		IPoolLeaseFactory Lease { get; }
	}
}
