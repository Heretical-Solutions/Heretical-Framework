using System.Collections.Generic;
using System.Threading;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Persistence service for versioned <c>.ftxmeta</c> checkpoints (spec §7).
	/// Writes are atomic (tmp + overwrite). Throttling is applied by the caller
	/// (the runner) via <c>force</c> semantics on save.
	/// </summary>
	public interface ICheckpointStore
	{
		/// <summary>
		/// Saves the checkpoint atomically (write <c>.tmp</c>, then overwrite).
		/// When <paramref name="force"/> is false and less than
		/// CheckpointMinIntervalMs has elapsed since the last write of this path,
		/// the write is skipped (throttle). Forced writes always happen
		/// (pause / cancel / finalize).
		/// </summary>
		/// <returns>True if the checkpoint was actually written.</returns>
		bool TrySave(
			string checkpointPath,
			TransferCheckpoint checkpoint,
			bool force = false,
			CancellationToken ct = default);

		/// <summary>
		/// Loads a checkpoint. Returns null when the file is missing, corrupt,
		/// has an unsupported version, or is a Stream-mode artifact (never
		/// persisted by this module). Corrupt files are tolerated and logged,
		/// never thrown.
		/// </summary>
		TransferCheckpoint TryLoad(
			string checkpointPath,
			CancellationToken ct = default);

		/// <summary>Deletes the checkpoint file if it exists.</summary>
		void Delete(string checkpointPath);

		/// <summary>
		/// Non-recursive <c>*.ftxmeta</c> scan of a directory; corrupt files are
		/// skipped with a log entry. Never throws on bad content.
		/// </summary>
		IReadOnlyList<PersistedTransferDescriptor> DiscoverPersisted(string directory);
	}
}
