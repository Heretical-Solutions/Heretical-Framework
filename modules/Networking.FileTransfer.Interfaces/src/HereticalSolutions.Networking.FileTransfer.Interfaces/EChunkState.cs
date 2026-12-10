namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Per-chunk state as published in snapshots (spec §3 <see cref="TransferSnapshot.ChunkMap"/>).
	/// </summary>
	public enum EChunkState
	{
		/// <summary>Not yet dispatched (or aborted by pause and awaiting refetch).</summary>
		Pending,

		/// <summary>Fetch currently in flight.</summary>
		InFlight,

		/// <summary>Storage write completed; eligible for checkpointing as written.</summary>
		Written,

		/// <summary>Chunk fetch failed (terminal for the job after retry exhaustion).</summary>
		Failed,

		/// <summary>Chunk fetch cancelled (job-level cancel / discovery overshoot prune).</summary>
		Cancelled
	}
}
