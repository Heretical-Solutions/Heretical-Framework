namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// What a pool's <c>Pop</c> does when no pushed element is available.
	/// </summary>
	public enum EDrainResponse
	{
		/// <summary>Grow per the growth rule, then pop. Subject to max capacity.</summary>
		EXPAND,

		/// <summary>No growth. <c>TryPop</c> returns false; <c>Pop</c> throws.</summary>
		TRY_POP,

		/// <summary>No growth. <c>Pop</c> throws <see cref="PoolExhaustedException"/>.</summary>
		THROW,

		/// <summary>Steal the oldest checked-out element (lease pools only).</summary>
		RECYCLE_OLDEST,

		/// <summary>Steal the least-recently-used checked-out element (lease pools only).</summary>
		RECYCLE_LRU,

		/// <summary>Suspend until another element is pushed (async pools only).</summary>
		WAIT
	}
}
