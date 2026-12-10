namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Description of a resumable transfer found on disk (spec §3, §7).
	/// Produced by <see cref="ITransferClient.DiscoverPersisted"/> and consumed by
	/// <see cref="ITransferClient.ResumePersistedAsync"/>. Mutable DTO so the caller
	/// can adjust (e.g. rewrite the URL) before resuming.
	/// </summary>
	public sealed class PersistedTransferDescriptor
	{
		/// <summary>Original remote URL.</summary>
		public string Url;

		/// <summary>Destination file path of the partial download.</summary>
		public string DestinationPath;

		/// <summary>Path of the <c>.ftxmeta</c> checkpoint file.</summary>
		public string CheckpointPath;

		/// <summary>Acquisition mode recorded in the checkpoint (never Stream — §7).</summary>
		public EAcquisitionMode Mode;

		/// <summary>Total bytes; -1 unknown (RangeDiscovery before terminator).</summary>
		public long TotalBytes;

		/// <summary>Bytes marked written in the checkpoint.</summary>
		public long BytesWritten;

		/// <summary>0..1, or -1 indeterminate.</summary>
		public float Progress;
	}
}
