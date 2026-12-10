using System;

using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	[TestFixture]
	public class CheckpointRestoreLogicTests
	{
		private static TransferCheckpoint Checkpoint(
			EAcquisitionMode mode,
			long totalBytes,
			bool discoveryComplete,
			params (long Start, long End, bool Written)[] chunks)
		{
			var checkpoint = new TransferCheckpoint
			{
				Url = "https://example.com/file.bin",
				ResolvedUrl = "https://example.com/file.bin",
				DestinationPath = "/tmp/data.bin",
				Mode = mode,
				TotalBytes = totalBytes,
				DiscoveryComplete = discoveryComplete,
				ChecksumType = EChecksumType.Sha256,
				CreatedUtc = DateTimeOffset.UnixEpoch,
				UpdatedUtc = DateTimeOffset.UnixEpoch
			};

			foreach ((long start, long end, bool written) in chunks)
				checkpoint.Chunks.Add(new CheckpointChunkEntry(start, end, written));

			return checkpoint;
		}

		[Test]
		public void KnownSize_LengthMatches_Resumes()
		{
			TransferCheckpoint checkpoint = Checkpoint(
				EAcquisitionMode.KnownSize,
				totalBytes: 8192,
				discoveryComplete: false,
				(0, 4095, true),
				(4096, 8191, false));

			CheckpointRestorePlan plan = CheckpointRestoreLogic.Evaluate(
				checkpoint,
				destinationExists: true,
				destinationLength: 8192);

			Assert.AreEqual(ECheckpointRestoreStatus.Resume, plan.Status, plan.Reason);
			Assert.AreEqual(1, plan.WrittenChunks.Count);
			Assert.AreEqual(0, plan.WrittenChunks[0].Start);
		}

		[Test]
		public void KnownSize_TruncatedDestination_FreshStarts()
		{
			TransferCheckpoint checkpoint = Checkpoint(
				EAcquisitionMode.KnownSize,
				totalBytes: 8192,
				discoveryComplete: false,
				(0, 4095, true));

			CheckpointRestorePlan plan = CheckpointRestoreLogic.Evaluate(
				checkpoint,
				destinationExists: true,
				destinationLength: 4096);

			Assert.AreEqual(ECheckpointRestoreStatus.FreshStartRequired, plan.Status);
			Assert.NotNull(plan.Reason);
		}

		[Test]
		public void KnownSize_MissingDestination_FreshStarts()
		{
			TransferCheckpoint checkpoint = Checkpoint(
				EAcquisitionMode.KnownSize,
				totalBytes: 8192,
				discoveryComplete: false,
				(0, 4095, true));

			CheckpointRestorePlan plan = CheckpointRestoreLogic.Evaluate(
				checkpoint,
				destinationExists: false,
				destinationLength: 0);

			Assert.AreEqual(ECheckpointRestoreStatus.FreshStartRequired, plan.Status);
		}

		[Test]
		public void RangeDiscovery_Complete_BehavesLikeKnownSize()
		{
			TransferCheckpoint checkpoint = Checkpoint(
				EAcquisitionMode.RangeDiscovery,
				totalBytes: 8192,
				discoveryComplete: true,
				(0, 4095, true),
				(4096, 8191, false));

			CheckpointRestorePlan resumed = CheckpointRestoreLogic.Evaluate(
				checkpoint, destinationExists: true, destinationLength: 8192);

			Assert.AreEqual(ECheckpointRestoreStatus.Resume, resumed.Status, resumed.Reason);

			CheckpointRestorePlan mismatch = CheckpointRestoreLogic.Evaluate(
				checkpoint, destinationExists: true, destinationLength: 5000);

			Assert.AreEqual(ECheckpointRestoreStatus.FreshStartRequired, mismatch.Status);
		}

		[Test]
		public void RangeDiscovery_Partial_FrontierResumesFromHighestWrittenEnd()
		{
			// Chunk map grew speculatively: chunk 2 was dispatched but never written;
			// the file's high-water mark equals the highest chunk end + 1.
			TransferCheckpoint checkpoint = Checkpoint(
				EAcquisitionMode.RangeDiscovery,
				totalBytes: -1,
				discoveryComplete: false,
				(0, 4095, true),
				(4096, 8191, true),
				(8192, 12287, false));

			CheckpointRestorePlan plan = CheckpointRestoreLogic.Evaluate(
				checkpoint,
				destinationExists: true,
				destinationLength: 12288);

			Assert.AreEqual(ECheckpointRestoreStatus.Resume, plan.Status, plan.Reason);

			Assert.AreEqual(
				8192,
				plan.FrontierOffset,
				"frontier resumes from the highest written end + 1");

			Assert.AreEqual(2, plan.WrittenChunks.Count);
		}

		[Test]
		public void RangeDiscovery_Partial_LengthMismatch_FreshStarts()
		{
			TransferCheckpoint checkpoint = Checkpoint(
				EAcquisitionMode.RangeDiscovery,
				totalBytes: -1,
				discoveryComplete: false,
				(0, 4095, true),
				(4096, 8191, false));

			CheckpointRestorePlan plan = CheckpointRestoreLogic.Evaluate(
				checkpoint,
				destinationExists: true,
				destinationLength: 10_000);

			Assert.AreEqual(ECheckpointRestoreStatus.FreshStartRequired, plan.Status);
		}

		[Test]
		public void Stream_IsNeverResumable()
		{
			TransferCheckpoint checkpoint = Checkpoint(
				EAcquisitionMode.Stream,
				totalBytes: -1,
				discoveryComplete: false,
				(0, 4095, true));

			CheckpointRestorePlan plan = CheckpointRestoreLogic.Evaluate(
				checkpoint, destinationExists: true, destinationLength: 4096);

			Assert.AreEqual(ECheckpointRestoreStatus.FreshStartRequired, plan.Status);
		}
	}
}
