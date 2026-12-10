namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// One chunk entry in the versioned checkpoint file (spec §7 schema).
	/// Inclusive byte range [Start, End] plus the written flag.
	/// </summary>
	public sealed class CheckpointChunkEntry
	{
		/// <summary>Inclusive start offset.</summary>
		public long Start;

		/// <summary>Inclusive end offset.</summary>
		public long End;

		/// <summary>
		/// True only after the storage write for this chunk has completed
		/// (D4: partial/aborted chunks are never checkpointed as written).
		/// </summary>
		public bool Written;

		/// <summary>Creates a chunk entry.</summary>
		public CheckpointChunkEntry(long start, long end, bool written)
		{
			Start = start;
			End = end;
			Written = written;
		}
	}
}
