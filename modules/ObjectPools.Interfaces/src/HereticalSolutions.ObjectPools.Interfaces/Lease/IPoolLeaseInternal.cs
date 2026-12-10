namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Internal surface of a pool lease, used by the pool core and builder. Not
	/// intended for consumers.
	/// </summary>
	/// <typeparam name="T">The type of the pooled value.</typeparam>
	public interface IPoolLeaseInternal<T>
	{
		/// <summary>
		/// The pool this lease returns to. Set once via <see cref="SetPool"/>.
		/// </summary>
		ILeasePool<T> Pool { get; }

		/// <summary>
		/// Sets the pool this lease returns to. Called exactly once by the builder
		/// (with the outermost decorator layer) after the decorator stack is
		/// complete, and on later-allocated leases at creation.
		/// </summary>
		/// <param name="pool">The outermost pool layer.</param>
		/// <exception cref="PoolException">
		/// Thrown on a second call — the pool reference is set-once.
		/// </exception>
		void SetPool(
			ILeasePool<T> pool);

		/// <summary>
		/// Sets the lifecycle status. Called only by the pool core, which guards
		/// transitions (e.g. double-push protection).
		/// </summary>
		/// <param name="status">The new status.</param>
		void SetStatus(
			EPoolLeaseStatus status);
	}
}
