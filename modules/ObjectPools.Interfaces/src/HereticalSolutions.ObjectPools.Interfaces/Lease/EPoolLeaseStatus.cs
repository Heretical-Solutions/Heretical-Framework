namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// The lifecycle status of a pooled lease.
	/// </summary>
	public enum EPoolLeaseStatus
	{
		/// <summary>
		/// The lease exists but its <c>Value</c> has not been allocated yet
		/// (lazy value initialisation) or has not been adopted.
		/// </summary>
		UNINITIALIZED,

		/// <summary>
		/// The lease is currently checked out from the pool.
		/// </summary>
		POPPED,

		/// <summary>
		/// The lease is available in the pool.
		/// </summary>
		PUSHED
	}
}
