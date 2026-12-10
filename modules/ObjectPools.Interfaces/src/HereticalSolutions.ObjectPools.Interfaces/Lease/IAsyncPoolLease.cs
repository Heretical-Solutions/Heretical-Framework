using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Metadata;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Async variant of <see cref="IPoolLease{T}"/>. Self-return
	/// (<see cref="Push"/>) is async and honours the async tail's cancellation.
	/// </summary>
	/// <typeparam name="T">The type of the pooled value.</typeparam>
	public interface IAsyncPoolLease<T>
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
		/// Returns this lease to its pool's outermost layer. A no-op if the lease
		/// is not currently <see cref="EPoolLeaseStatus.POPPED"/>.
		/// </summary>
		/// <param name="asyncContext">Async execution context (cancellation, progress).</param>
		Task Push(
			AsyncExecutionContext asyncContext);
	}
}
