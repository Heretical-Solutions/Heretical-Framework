using System.Linq;

using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	[TestFixture]
	public class TransferSnapshotTests
	{
		[Test]
		public void ChunkMap_IsCopiedOnPublish()
		{
			var chunkMap = new[]
			{
				EChunkState.Written,
				EChunkState.InFlight,
				EChunkState.Pending
			};

			var snapshot = new TransferSnapshot(
				jobId: "job-1",
				url: "https://example.com/file.bin",
				destinationPath: "/tmp/data.bin",
				status: ETransferStatus.Downloading,
				mode: EAcquisitionMode.KnownSize,
				totalBytes: 8192,
				bytesDownloaded: 4096,
				progress: 0.5f,
				bytesPerSecond: 1024,
				chunksTotal: 3,
				chunksWritten: 1,
				chunkMap: chunkMap,
				resumable: true,
				error: null);

			// Mutating the source array after construction must not affect the snapshot.
			chunkMap[0] = EChunkState.Failed;

			Assert.AreEqual(EChunkState.Written, snapshot.ChunkMap[0]);
			Assert.AreEqual(EChunkState.InFlight, snapshot.ChunkMap[1]);
			Assert.AreEqual(EChunkState.Pending, snapshot.ChunkMap[2]);
			Assert.AreEqual(3, snapshot.ChunkMap.Count);
		}

		[Test]
		public void NullChunkMap_BecomesEmpty()
		{
			var snapshot = new TransferSnapshot(
				"job-1", "url", "dest",
				ETransferStatus.Probing, EAcquisitionMode.Stream,
				-1, 0, -1f, 0, 0, 0,
				null, false, null);

			Assert.NotNull(snapshot.ChunkMap);
			Assert.AreEqual(0, snapshot.ChunkMap.Count);
		}

		[Test]
		public void AllFields_ArePreserved()
		{
			var snapshot = new TransferSnapshot(
				jobId: "job-7",
				url: "https://example.com/a",
				destinationPath: "/tmp/a",
				status: ETransferStatus.Verifying,
				mode: EAcquisitionMode.RangeDiscovery,
				totalBytes: 123,
				bytesDownloaded: 122,
				progress: 0.99f,
				bytesPerSecond: 7,
				chunksTotal: 2,
				chunksWritten: 2,
				chunkMap: new[] { EChunkState.Written, EChunkState.Written },
				resumable: true,
				error: "none");

			Assert.AreEqual("job-7", snapshot.JobId);
			Assert.AreEqual("https://example.com/a", snapshot.Url);
			Assert.AreEqual("/tmp/a", snapshot.DestinationPath);
			Assert.AreEqual(ETransferStatus.Verifying, snapshot.Status);
			Assert.AreEqual(EAcquisitionMode.RangeDiscovery, snapshot.Mode);
			Assert.AreEqual(123, snapshot.TotalBytes);
			Assert.AreEqual(122, snapshot.BytesDownloaded);
			Assert.AreEqual(0.99f, snapshot.Progress);
			Assert.AreEqual(7, snapshot.BytesPerSecond);
			Assert.AreEqual(2, snapshot.ChunksTotal);
			Assert.AreEqual(2, snapshot.ChunksWritten);
			Assert.AreEqual(2, snapshot.ChunkMap.Count());
			Assert.IsTrue(snapshot.Resumable);
			Assert.AreEqual("none", snapshot.Error);
		}
	}
}
