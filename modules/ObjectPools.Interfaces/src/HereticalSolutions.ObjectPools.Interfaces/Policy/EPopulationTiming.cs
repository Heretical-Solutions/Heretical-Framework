namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// When the initial population is allocated. Orthogonal to
	/// <see cref="EValueInit"/> (which governs when a lease's value is allocated).
	/// </summary>
	public enum EPopulationTiming
	{
		/// <summary>Allocate the initial population at build time.</summary>
		EAGER,

		/// <summary>
		/// Defer initial allocation until first drain. A freshly-built pool
		/// allocates nothing upfront, avoiding alloc spikes at build/scene time.
		/// </summary>
		LAZY
	}
}
