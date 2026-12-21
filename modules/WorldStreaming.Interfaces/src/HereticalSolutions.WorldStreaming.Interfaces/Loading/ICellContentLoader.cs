namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Pluggable cell-content backend (spec §4.5). Interprets loader-specific
	/// asset keys; the orchestrator never parses them.
	/// </summary>
	/// <remarks>
	/// Implementations must keep <see cref="Cancel"/> and
	/// <see cref="Release"/> idempotent and safe against handles in any
	/// state. Multi-cell assets (§2.1) must be acquired once per asset key —
	/// a wide/rotated asset referenced by N cells loads exactly once; the
	/// residency registry counts cell-references.
	/// </remarks>
	public interface ICellContentLoader
	{
		/// <summary>
		/// Starts loading a cell's content and returns its handle.
		/// </summary>
		IStreamingHandle BeginLoad(in StreamingCellDescriptor cell, LoadPriority priority);

		/// <summary>
		/// Cancels an in-flight load. Safe on handles in any state;
		/// idempotent. Partial progress is released.
		/// </summary>
		void Cancel(IStreamingHandle handle);

		/// <summary>
		/// Decrements the handle's refcount; the actual unload happens when
		/// the count reaches zero.
		/// </summary>
		void Release(IStreamingHandle handle);
	}
}
