namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Measured/estimated cost of a residency. Manifest estimates are the
	/// reservation currency; measured values refine them at runtime.
	/// </summary>
	public interface IMemoryEstimator
	{
		/// <summary>
		/// Estimates the residency cost of a cell before it is loaded.
		/// </summary>
		long Estimate(in StreamingCellDescriptor descriptor);

		/// <summary>
		/// Refines the estimate from measured post-load content, or returns
		/// -1 when the backend cannot measure.
		/// </summary>
		long Measure(in StreamingCellDescriptor descriptor, ILoadedContent content);
	}
}
