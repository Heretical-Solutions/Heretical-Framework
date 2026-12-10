using System.Collections.Generic;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Outcome of evaluating a checkpoint against the destination file on disk
	/// (spec §7 restore rules).
	/// </summary>
	public enum ECheckpointRestoreStatus
	{
		/// <summary>Checkpoint is consistent with the file; resume may proceed.</summary>
		Resume,

		/// <summary>Any inconsistency: abort the restore and start fresh (spec §7).</summary>
		FreshStartRequired
	}

	/// <summary>
	/// A validated resume plan produced from a checkpoint plus destination-file facts.
	/// </summary>
	public readonly struct CheckpointRestorePlan
	{
		/// <summary>Creates a plan.</summary>
		public CheckpointRestorePlan(
			ECheckpointRestoreStatus status,
			string reason,
			long frontierOffset,
			List<CheckpointChunkEntry> writtenChunks)
		{
			Status = status;
			Reason = reason;
			FrontierOffset = frontierOffset;
			WrittenChunks = writtenChunks;
		}

		/// <summary>Whether resume may proceed or a fresh start is required.</summary>
		public ECheckpointRestoreStatus Status { get; }

		/// <summary>Human-readable rejection reason when <see cref="Status"/> is FreshStartRequired.</summary>
		public string Reason { get; }

		/// <summary>
		/// RangeDiscovery-without-terminator only: the discovery frontier resumes from
		/// the highest written end + 1 (spec §7). -1 when not applicable.
		/// </summary>
		public long FrontierOffset { get; }

		/// <summary>Chunks recorded as written (trusted — spec §3 caveat "whole-file trust on resume").</summary>
		public List<CheckpointChunkEntry> WrittenChunks { get; }
	}

	/// <summary>
	/// Pure restore-rule evaluation for <c>.ftxmeta</c> checkpoints (spec §7).
	/// Extracted so the rules are unit-testable without a running runner:
	///  - KnownSize: destination exists, length == totalBytes (pre-allocated).
	///  - RangeDiscovery with discoveryComplete: same as KnownSize.
	///  - RangeDiscovery without: chunk map applied; frontier resumes from the highest
	///    written end; the file length may sit anywhere between the written
	///    high-water mark and the highest chunk-map end (abort-on-pause leaves
	///    completed-but-unrecorded writes on disk and never records aborted
	///    ones — D4); a length beyond the chunk map means foreign content.
	///  - Stream: never resumable (no checkpoint is ever written for Stream).
	/// Anything else → fresh-start fallback.
	/// </summary>
	public static class CheckpointRestoreLogic
	{
		/// <summary>
		/// Evaluates a checkpoint against the destination file's existence and length.
		/// Never throws on inconsistent content — inconsistency yields FreshStartRequired.
		/// </summary>
		public static CheckpointRestorePlan Evaluate(
			TransferCheckpoint checkpoint,
			bool destinationExists,
			long destinationLength)
		{
			if (checkpoint == null)
			{
				return Reject("No checkpoint supplied.");
			}

			if (checkpoint.Mode == EAcquisitionMode.Stream)
			{
				return Reject("Stream-mode transfers are never resumable (spec §7).");
			}

			if (!destinationExists)
			{
				return Reject("Destination file does not exist.");
			}

			bool discoveryComplete =
				checkpoint.Mode == EAcquisitionMode.KnownSize
				|| checkpoint.DiscoveryComplete;

			if (discoveryComplete)
			{
				if (checkpoint.TotalBytes < 0)
				{
					return Reject("Checkpoint claims completion but has no total size.");
				}

				if (destinationLength != checkpoint.TotalBytes)
				{
					return Reject(
						$"Destination length {destinationLength} does not match the " +
						$"checkpointed total {checkpoint.TotalBytes} (pre-allocated file " +
						"was truncated or replaced).");
				}

				return Accept(-1, WrittenChunksOf(checkpoint));
			}

			// RangeDiscovery without a terminator: the file grows as chunks
			// are written, never pre-allocated (spec §7). A chunk's bytes can
			// legitimately reach the file BEFORE the runner records the chunk
			// as written (abort-on-pause discards the in-memory partial state
			// while the completed storage write stays on disk — D4), so the
			// destination may be LONGER than the written chunks' high-water
			// mark; seeding re-discovers everything past the frontier. The
			// destination may also be SHORTER than the written high-water
			// mark when a chunk's writes never survived a kill; seeding
			// trusts the written entries and the pending speculative tail is
			// re-fetched from the frontier (spec §7). Only a length BEYOND the
			// highest chunk-map end + 1 proves foreign content — nothing the
			// job ever dispatched starts there (pending speculative entries
			// mark the dispatched frontier even when they wrote nothing).
			long highWaterMark = 0;
			long highestWrittenEnd = -1;

			for (int i = 0; i < checkpoint.Chunks.Count; i++)
			{
				CheckpointChunkEntry chunk = checkpoint.Chunks[i];

				long chunkEnd = chunk.End + 1;

				if (chunkEnd > highWaterMark)
					highWaterMark = chunkEnd;

				if (chunk.Written && chunk.End > highestWrittenEnd)
					highestWrittenEnd = chunk.End;
			}

			if (destinationLength > highWaterMark)
			{
				return Reject(
					$"Destination length {destinationLength} exceeds the chunk-map " +
					$"high-water mark {highWaterMark}.");
			}

			return Accept(highestWrittenEnd + 1, WrittenChunksOf(checkpoint));
		}

		private static List<CheckpointChunkEntry> WrittenChunksOf(TransferCheckpoint checkpoint)
		{
			var written = new List<CheckpointChunkEntry>();

			for (int i = 0; i < checkpoint.Chunks.Count; i++)
			{
				if (checkpoint.Chunks[i].Written)
					written.Add(checkpoint.Chunks[i]);
			}

			return written;
		}

		private static CheckpointRestorePlan Accept(
			long frontierOffset,
			List<CheckpointChunkEntry> writtenChunks)
		{
			return new CheckpointRestorePlan(
				ECheckpointRestoreStatus.Resume,
				null,
				frontierOffset,
				writtenChunks);
		}

		private static CheckpointRestorePlan Reject(string reason)
		{
			return new CheckpointRestorePlan(
				ECheckpointRestoreStatus.FreshStartRequired,
				reason,
				-1,
				null);
		}
	}
}
