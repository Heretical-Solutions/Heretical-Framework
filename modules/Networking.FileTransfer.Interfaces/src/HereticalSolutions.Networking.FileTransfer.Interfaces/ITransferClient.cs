using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Public entry point of the file transfer module (spec §3).
	/// No mutable job objects escape the client: consumers observe jobs exclusively
	/// through immutable <see cref="TransferSnapshot"/>s.
	/// </summary>
	public interface ITransferClient : IDisposable
	{
		/// <summary>
		/// Published by the owning runner, throttled (~250 ms) plus on every status
		/// transition and chunk-state change. Raised on thread-pool threads;
		/// marshalling to a UI/main thread is the consumer's responsibility.
		/// </summary>
		event Action<TransferSnapshot> SnapshotChanged;

		/// <summary>
		/// Validates the request, guards against duplicate destination paths among
		/// active jobs, probes, and returns the job id once the job is Downloading.
		/// Throws for fatal probe errors (e.g. 404) and for Stream when
		/// AllowStreamFallback is false.
		/// </summary>
		Task<string> BeginAsync(TransferRequest request, CancellationToken ct = default);

		/// <summary>
		/// Pauses the job: aborts in-flight fetches (D4), discards partial chunk
		/// buffers, flushes the checkpoint. False when the job does not exist or is
		/// not in a pausable state.
		/// </summary>
		Task<bool> PauseAsync(string jobId);

		/// <summary>Resumes a paused job; re-fetches ranges aborted by the pause.</summary>
		Task<bool> ResumeAsync(string jobId, CancellationToken ct = default);

		/// <summary>Cancels the job immediately; deletes the partial file unless kept by flag.</summary>
		Task<bool> CancelAsync(string jobId, bool deletePartialFile = true);

		/// <summary>Last published snapshot for a job; null when unknown.</summary>
		TransferSnapshot GetSnapshot(string jobId);

		/// <summary>Last published snapshots of all jobs (active and terminal).</summary>
		IReadOnlyList<TransferSnapshot> GetSnapshots();

		/// <summary>
		/// Non-recursive <c>*.ftxmeta</c> scan of a directory. Corrupt files
		/// (including version mismatches) are skipped with a log entry.
		/// Only surfaces resumable work (Stream jobs leave no checkpoint).
		/// </summary>
		IReadOnlyList<PersistedTransferDescriptor> DiscoverPersisted(string directory);

		/// <summary>
		/// Resumes a transfer described by a discovered descriptor, applying the
		/// restore rules of spec §7. Falls back to a fresh start on any restore
		/// inconsistency.
		/// </summary>
		Task<string> ResumePersistedAsync(
			PersistedTransferDescriptor descriptor,
			CancellationToken ct = default);
	}
}
