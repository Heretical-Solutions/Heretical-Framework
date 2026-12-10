using HereticalSolutions.Metadata;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// A lease on a pooled instance of <typeparamref name="T"/>: the "remote
	/// control" a lease pool hands out instead of a bare value. Carries the value,
	/// its lifecycle status, strongly-typed metadata, and the ability to return
	/// itself to its pool via <see cref="Push()"/> without the caller naming the
	/// pool.
	/// </summary>
	/// <typeparam name="T">The type of the pooled value.</typeparam>
	public interface IPoolLease<T>
	{
		/// <summary>
		/// The pooled value. Allocated eagerly or lazily per the pool's
		/// <c>PoolPolicy.ValueInit</c>, or set by adoption.
		/// </summary>
		T Value { get; set; }

		/// <summary>
		/// The current lifecycle status. Read-only here; transitions are performed
		/// by the pool core via the internal contract.
		/// </summary>
		EPoolLeaseStatus Status { get; }

		/// <summary>
		/// Strongly-typed metadata attached to this lease.
		/// </summary>
		IMetadata Metadata { get; }

		/// <summary>
		/// Returns this lease to its pool. Always targets the outermost decorator
		/// layer (injected by the builder), never an inner layer. A no-op if the
		/// lease is not currently <see cref="EPoolLeaseStatus.POPPED"/>.
		/// </summary>
		void Push();
	}
}
