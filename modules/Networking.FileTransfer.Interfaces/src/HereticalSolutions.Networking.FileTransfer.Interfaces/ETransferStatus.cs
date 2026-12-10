namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Transfer job lifecycle status (see spec §5 state machine).
	/// Transitions are owned exclusively by the job's runner actor.
	/// </summary>
	public enum ETransferStatus
	{
		/// <summary>Job accepted, queued for the runner.</summary>
		Queued,

		/// <summary>Probing the remote resource to detect the acquisition mode.</summary>
		Probing,

		/// <summary>Chunks/body are being fetched.</summary>
		Downloading,

		/// <summary>Paused by request; in-flight fetches are aborted (D4: abort-on-pause).</summary>
		Paused,

		/// <summary>Trimming, flushing and closing the destination file.</summary>
		Finalizing,

		/// <summary>Verifying the whole-file checksum.</summary>
		Verifying,

		/// <summary>Terminal: file complete (and verified, when a checksum was supplied).</summary>
		Completed,

		/// <summary>Terminal: unrecoverable failure. Checkpoint and partial data are kept.</summary>
		Failed,

		/// <summary>Terminal: cancelled by request. Partial data deleted unless kept by flag.</summary>
		Cancelled
	}
}
