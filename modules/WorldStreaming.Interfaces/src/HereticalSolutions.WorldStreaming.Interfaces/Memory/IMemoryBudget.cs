namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Hard memory budget for streaming residency (spec §4.6). Estimates
	/// come from the manifest; measured values refine them at runtime.
	/// </summary>
	public interface IMemoryBudget
	{
		/// <summary>Hard cap in bytes. Residency must never exceed it.</summary>
		long CeilingBytes { get; }

		/// <summary>Current usage in bytes (measured where possible).</summary>
		long CurrentBytes { get; }

		/// <summary>
		/// Soft reservation before a load starts. Returns false when the
		/// reservation would exceed the ceiling.
		/// </summary>
		bool TryReserve(long bytes, StreamingCellId forCell);

		/// <summary>Releases a previously made reservation.</summary>
		void Release(long bytes, StreamingCellId forCell);

		/// <summary>Raised whenever a reservation attempt trips the ceiling.</summary>
		event System.Action<StreamingCellId> CeilingTripped;
	}
}
