namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// A pool that hands out <see cref="IPoolLease{T}"/> leases rather than bare
	/// values. Each lease carries its value, lifecycle status, metadata, and a
	/// self-return (<see cref="IPoolLease{T}.Push"/>) to the pool's outermost
	/// layer.
	/// </summary>
	/// <typeparam name="T">The type of the pooled value.</typeparam>
	public interface ILeasePool<T>
		: IPool<IPoolLease<T>>
	{
		/// <summary>
		/// Attempts to adopt an externally-created value into a pre-allocated,
		/// value-uninitialized lease (e.g. a scene object that died). The lease is
		/// the scarce pre-allocated resource; the value arrives from outside. No
		/// resize is performed.
		/// </summary>
		/// <param name="externalValue">The externally-created value to adopt.</param>
		/// <param name="lease">
		/// The lease that now wraps <paramref name="externalValue"/>, if adoption
		/// succeeded.
		/// </param>
		/// <returns>
		/// True if a value-uninitialized lease was available and the value was
		/// adopted; false otherwise.
		/// </returns>
		bool TryAdopt(
			T externalValue,
			out IPoolLease<T> lease);
	}
}
