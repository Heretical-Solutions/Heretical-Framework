using HereticalSolutions.Metadata;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Builds pool leases (the wrappers a lease pool hands out).
	/// </summary>
	public interface IPoolLeaseFactory
	{
		/// <summary>
		/// Builds a lease of the kind appropriate to the storage strategy.
		/// </summary>
		/// <typeparam name="T">The value type.</typeparam>
		/// <param name="kind">The storage kind (selects plain / array-index / linked-list-link lease).</param>
		/// <param name="metadata">The lease's strongly-typed metadata.</param>
		IPoolLease<T> Build<T>(
			EPoolStorageKind kind,
			IMetadata metadata);

		/// <summary>
		/// Builds an async lease of the kind appropriate to the storage strategy.
		/// </summary>
		/// <typeparam name="T">The value type.</typeparam>
		/// <param name="kind">The storage kind.</param>
		/// <param name="metadata">The lease's strongly-typed metadata.</param>
		IAsyncPoolLease<T> BuildAsync<T>(
			EPoolStorageKind kind,
			IMetadata metadata);
	}
}
