namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Delegate-based notifications of the streaming pipeline (spec §4.7).
	/// No message-bus dependency; a null-object implementation ships for
	/// hosts that do not consume events.
	/// </summary>
	public interface IStreamingEvents
	{
		/// <summary>A cell's load op was queued.</summary>
		event System.Action<StreamingCellId> CellQueued;

		/// <summary>A cell's load started.</summary>
		event System.Action<StreamingCellId> CellLoading;

		/// <summary>A cell became resident (content loaded and presented).</summary>
		event System.Action<StreamingCellId> CellResident;

		/// <summary>A cell was unloaded.</summary>
		event System.Action<StreamingCellId> CellUnloaded;

		/// <summary>A cell was promoted (child → parent level residency).</summary>
		event System.Action<StreamingCellId> CellPromoted;

		/// <summary>A cell was demoted (parent → children level residency).</summary>
		event System.Action<StreamingCellId> CellDemoted;

		/// <summary>An eviction pass started.</summary>
		event System.Action<long> EvictionStarted;

		/// <summary>An eviction pass completed; payload = cells evicted.</summary>
		event System.Action<int> EvictionCompleted;

		/// <summary>A budget tripped (memory ceiling or pass budget).</summary>
		event System.Action<string> BudgetTripped;

		/// <summary>A cell load failed.</summary>
		event System.Action<StreamingCellId, string> LoadFailed;
	}
}
