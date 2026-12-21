namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Mutable delegate-based event hub implementing
	/// <see cref="IStreamingEvents"/>.
	/// </summary>
	public sealed class StreamingEvents : IStreamingEvents
	{
		/// <inheritdoc/>
		public event System.Action<StreamingCellId> CellQueued;

		/// <inheritdoc/>
		public event System.Action<StreamingCellId> CellLoading;

		/// <inheritdoc/>
		public event System.Action<StreamingCellId> CellResident;

		/// <inheritdoc/>
		public event System.Action<StreamingCellId> CellUnloaded;

		/// <inheritdoc/>
		public event System.Action<StreamingCellId> CellPromoted;

		/// <inheritdoc/>
		public event System.Action<StreamingCellId> CellDemoted;

		/// <inheritdoc/>
		public event System.Action<long> EvictionStarted;

		/// <inheritdoc/>
		public event System.Action<int> EvictionCompleted;

		/// <inheritdoc/>
		public event System.Action<string> BudgetTripped;

		/// <inheritdoc/>
		public event System.Action<StreamingCellId, string> LoadFailed;

		/// <summary>Raises <see cref="CellQueued"/>.</summary>
		public void RaiseCellQueued(StreamingCellId cell) => CellQueued?.Invoke(cell);

		/// <summary>Raises <see cref="CellLoading"/>.</summary>
		public void RaiseCellLoading(StreamingCellId cell) => CellLoading?.Invoke(cell);

		/// <summary>Raises <see cref="CellResident"/>.</summary>
		public void RaiseCellResident(StreamingCellId cell) => CellResident?.Invoke(cell);

		/// <summary>Raises <see cref="CellUnloaded"/>.</summary>
		public void RaiseCellUnloaded(StreamingCellId cell) => CellUnloaded?.Invoke(cell);

		/// <summary>Raises <see cref="CellPromoted"/>.</summary>
		public void RaiseCellPromoted(StreamingCellId cell) => CellPromoted?.Invoke(cell);

		/// <summary>Raises <see cref="CellDemoted"/>.</summary>
		public void RaiseCellDemoted(StreamingCellId cell) => CellDemoted?.Invoke(cell);

		/// <summary>Raises <see cref="EvictionStarted"/>.</summary>
		public void RaiseEvictionStarted(long ceilingBytes) => EvictionStarted?.Invoke(ceilingBytes);

		/// <summary>Raises <see cref="EvictionCompleted"/>.</summary>
		public void RaiseEvictionCompleted(int evicted) => EvictionCompleted?.Invoke(evicted);

		/// <summary>Raises <see cref="BudgetTripped"/>.</summary>
		public void RaiseBudgetTripped(string budgetName) => BudgetTripped?.Invoke(budgetName);

		/// <summary>Raises <see cref="LoadFailed"/>.</summary>
		public void RaiseLoadFailed(StreamingCellId cell, string reason) => LoadFailed?.Invoke(cell, reason);
	}
}
