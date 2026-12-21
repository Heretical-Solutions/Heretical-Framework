using System;

namespace HereticalSolutions.WorldStreaming.Unity
{
	/// <summary>
	/// Delegating <see cref="IAssetInstanceAdapter"/> that routes Present /
	/// Hide to a per-call handler selected by the cell's content, keeping
	/// one residency table per backend while the scheduler sees a single
	/// adapter.
	/// </summary>
	public sealed class CompositeInstanceAdapter : IAssetInstanceAdapter
	{
		private readonly IAssetInstanceAdapter[] adapters;

		private readonly Func<ILoadedContent, IAssetInstanceAdapter> selector;

		/// <param name="adapters">The backends, in fallback order.</param>
		/// <param name="selector">
		/// Picks the backend for one content. Null (or a null result) falls
		/// back to the first adapter.
		/// </param>
		public CompositeInstanceAdapter(
			Func<ILoadedContent, IAssetInstanceAdapter> selector,
			params IAssetInstanceAdapter[] adapters)
		{
			if (adapters == null || adapters.Length == 0)
				throw new ArgumentException(
					"[CompositeInstanceAdapter] At least one adapter is required",
					nameof(adapters));

			this.adapters = adapters;
			this.selector = selector;
		}

		/// <inheritdoc/>
		public void Present(IStreamingCell cell, ILoadedContent content)
		{
			IAssetInstanceAdapter adapter =
				selector != null ? selector(content) : null;

			(adapter ?? adapters[0]).Present(cell, content);
		}

		/// <inheritdoc/>
		public void Hide(IStreamingCell cell)
		{
			// Hide is broadcast: a cell is presented through exactly one
			// backend, and every backend's Hide is a safe no-op for cells it
			// does not present.
			for (int i = 0; i < adapters.Length; i++)
				adapters[i].Hide(cell);
		}
	}
}
