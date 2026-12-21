namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Handle to one cell load (spec §4.5). Cancellation-safe: handles are
	/// refcounted and every terminal transition is idempotent.
	/// </summary>
	public interface IStreamingHandle
	{
		/// <summary>The cell this handle loads.</summary>
		StreamingCellId Cell { get; }

		/// <summary>Current load state.</summary>
		LoadState State { get; }

		/// <summary>Progress in [0, 1].</summary>
		float Progress { get; }

		/// <summary>
		/// Valid when <see cref="State"/> == <see cref="LoadState.Ready"/>.
		/// </summary>
		bool TryGetResult(out ILoadedContent content);
	}
}
