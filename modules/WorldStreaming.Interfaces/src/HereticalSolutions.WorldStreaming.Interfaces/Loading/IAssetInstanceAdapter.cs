namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Presents/hides cell instances (pooled) — activation is separate from
	/// loading so pooling absorbs load/unload cycles: content is acquired
	/// (refcount), instances are rented from pools on
	/// <see cref="Present"/> and returned on <see cref="Hide"/>.
	/// </summary>
	public interface IAssetInstanceAdapter
	{
		/// <summary>Presents the cell's instances (pooled, inactive → active).</summary>
		void Present(IStreamingCell cell, ILoadedContent content);

		/// <summary>Hides the cell's instances (active → inactive, returned to pool).</summary>
		void Hide(IStreamingCell cell);
	}
}
