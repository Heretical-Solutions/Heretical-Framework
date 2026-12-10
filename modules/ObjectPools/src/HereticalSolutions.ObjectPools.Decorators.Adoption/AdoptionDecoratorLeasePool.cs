namespace HereticalSolutions.ObjectPools.Decorators.Adoption
{
	/// <summary>
	/// Exposes the lease tier's adoption (<see cref="ILeasePool{T}.TryAdopt"/>)
	/// through the decorator stack. The base <see cref="ADecoratorLeasePool{T}"/>
	/// already forwards <c>TryAdopt</c>; this decorator exists to make adoption an
	/// explicit, discoverable layer in the builder pipeline and a place for
	/// adoption-specific hooks (e.g. validating the foreign value) to live.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public sealed class AdoptionDecoratorLeasePool<T>
		: ADecoratorLeasePool<T>
	{
		public AdoptionDecoratorLeasePool(
			ILeasePool<T> innerPool)
			: base(innerPool)
		{
		}

		// TryAdopt is forwarded by the base class. Override OnAfterPush /
		// OnAfterPop here if adoption-specific behaviour is needed.
	}
}
