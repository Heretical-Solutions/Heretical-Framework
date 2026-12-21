namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Opaque box of loaded cell content whose meaning the loader + adapter
	/// pair define (asset references, instantiated roots, scene handles).
	/// </summary>
	public interface ILoadedContent
	{
		/// <summary>The cell the content belongs to.</summary>
		StreamingCellId Cell { get; }

		/// <summary>
		/// Measured post-load cost in bytes, or -1 when the backend cannot
		/// measure (the memory budget then falls back to manifest estimates).
		/// </summary>
		long MeasuredBytes { get; }
	}
}
