using System;
using System.IO;
using System.Threading;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Resume-after-restart seeding of the transfer actor (spec §7, stage S8).
	/// The client loads the checkpoint, evaluates it with
	/// <see cref="CheckpointRestoreLogic"/> and seeds the runner here; the
	/// runner then skips the probe (the restore already validated the file)
	/// and enters the pipeline with the checkpointed chunk map applied.
	///
	/// Trust model (spec §7 + caveats): chunks recorded as written are trusted
	/// — the whole-file checksum at finalize is the integrity backstop. Any
	/// restore inconsistency falls back to a fresh start (the caller re-enters
	/// via <see cref="ITransferClient.BeginAsync"/>).
	/// </summary>
	public sealed partial class TransferJobRunner
	{
		/// <summary>
		/// Seeds the runner from a validated checkpoint (called by the client
		/// before <see cref="RunAsync"/>). <paramref name="checkpoint"/> must
		/// have passed <see cref="CheckpointRestoreLogic.Evaluate"/>.
		/// </summary>
		public void SeedFromCheckpoint(TransferCheckpoint checkpoint)
		{
			if (checkpoint == null)
				throw new ArgumentNullException(nameof(checkpoint));

			resumedFromCheckpoint = true;

			mode = checkpoint.Mode;

			totalBytes = checkpoint.TotalBytes;

			resolvedUrl = string.IsNullOrEmpty(checkpoint.ResolvedUrl)
				? checkpoint.Url
				: checkpoint.ResolvedUrl;

			discoveryComplete = checkpoint.DiscoveryComplete;

			createdUtc = checkpoint.CreatedUtc;

			chunks = new System.Collections.Generic.List<ChunkRange>(checkpoint.Chunks.Count);

			long received = 0;

			for (int i = 0; i < checkpoint.Chunks.Count; i++)
			{
				CheckpointChunkEntry entry = checkpoint.Chunks[i];

				var chunk = new ChunkRange(entry.Start, entry.End)
				{
					State = entry.Written ? EChunkState.Written : EChunkState.Pending
				};

				chunks.Add(chunk);

				if (entry.Written)
					received += entry.End - entry.Start + 1;
			}

			bytesReceived.Set(received);

			if (mode == EAcquisitionMode.RangeDiscovery && !discoveryComplete)
			{
				// Frontier resumes from the highest written end (spec §7).
				long highestWrittenEnd = -1;

				for (int i = 0; i < checkpoint.Chunks.Count; i++)
				{
					if (checkpoint.Chunks[i].Written
						&& checkpoint.Chunks[i].End > highestWrittenEnd)
					{
						highestWrittenEnd = checkpoint.Chunks[i].End;
					}
				}

				checkpointFrontierOffset = highestWrittenEnd + 1;

				// Shrink the map to the frontier: pending speculative tail
				// entries (never written, possibly beyond the high-water mark)
				// are re-discovered fresh from the frontier.
				for (int i = chunks.Count - 1; i >= 0; i--)
				{
					if (chunks[i].State != EChunkState.Written
						&& chunks[i].Start >= checkpointFrontierOffset)
					{
						chunks.RemoveAt(i);
					}
				}
			}

			checkpointDirty = true; // re-save the resumed state
		}

		/// <summary>
		/// Opens storage for a checkpoint-resumed job (runner thread; called in
		/// place of the probe). The restore logic already validated the
		/// destination length against the checkpoint.
		/// </summary>
		private bool TrySeedFromCheckpoint()
		{
			storage = new PositionalFileStorage(logger);

			try
			{
				storage.Open(request.DestinationPath);
			}
			catch (Exception exception)
			{
				EnterFailed($"Could not open destination: {exception.Message}");

				return false;
			}

			return true;
		}
	}
}
