namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// What happens to an element evicted by shrink or recycle.
	/// </summary>
	public enum EElementDisposal
	{
		/// <summary>Call <c>ICleanuppable</c>/<c>IDisposable</c> on the element before eviction.</summary>
		DISPOSE,

		/// <summary>Remove the element without disposing it.</summary>
		DROP
	}
}
