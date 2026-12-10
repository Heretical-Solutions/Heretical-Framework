using System;
using System.IO;
using System.Threading;

using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	[TestFixture]
	public class CheckpointStoreTests
	{
		private TempScope scope;

		private CheckpointStore store;

		[SetUp]
		public void SetUp()
		{
			scope = new TempScope();

			store = new CheckpointStore(new CheckpointJsonSerializer(), minIntervalMs: 500);
		}

		[TearDown]
		public void TearDown()
		{
			scope.Dispose();
		}

		private TransferCheckpoint SampleCheckpoint(string destination)
		{
			var checkpoint = new TransferCheckpoint
			{
				Url = "https://example.com/file.bin",
				ResolvedUrl = "https://example.com/file.bin",
				DestinationPath = destination,
				Mode = EAcquisitionMode.KnownSize,
				TotalBytes = 8192,
				DiscoveryComplete = false,
				ExpectedChecksum = null,
				ChecksumType = EChecksumType.Sha256,
				CreatedUtc = new DateTimeOffset(2026, 9, 28, 12, 0, 0, TimeSpan.Zero),
				UpdatedUtc = new DateTimeOffset(2026, 9, 28, 12, 0, 0, TimeSpan.Zero)
			};

			checkpoint.Chunks.Add(new CheckpointChunkEntry(0, 4095, true));
			checkpoint.Chunks.Add(new CheckpointChunkEntry(4096, 8191, false));

			return checkpoint;
		}

		[Test]
		public void SaveThenLoad_RoundTrips()
		{
			string destination = scope.File("data.bin");
			string checkpointPath = CheckpointStore.GetCheckpointPath(destination);

			TransferCheckpoint checkpoint = SampleCheckpoint(destination);

			Assert.IsTrue(store.TrySave(checkpointPath, checkpoint, force: true));

			TransferCheckpoint loaded = store.TryLoad(checkpointPath);

			Assert.NotNull(loaded);
			Assert.AreEqual(checkpoint.Url, loaded.Url);
			Assert.AreEqual(checkpoint.Mode, loaded.Mode);
			Assert.AreEqual(checkpoint.TotalBytes, loaded.TotalBytes);
			Assert.AreEqual(2, loaded.Chunks.Count);
			Assert.IsTrue(loaded.Chunks[0].Written);
			Assert.IsFalse(loaded.Chunks[1].Written);
		}

		[Test]
		public void Save_IsAtomic_NoTmpRemains()
		{
			string destination = scope.File("data.bin");
			string checkpointPath = CheckpointStore.GetCheckpointPath(destination);

			Assert.IsTrue(store.TrySave(checkpointPath, SampleCheckpoint(destination), force: true));

			Assert.IsTrue(File.Exists(checkpointPath), "checkpoint exists");

			string[] leftovers = Directory.GetFiles(
				scope.DirectoryPath,
				"*" + CheckpointStore.TempExtension);

			Assert.AreEqual(0, leftovers.Length, "no .ftxmeta.tmp leftovers");

			// The final file is a complete document (never half-written).
			Assert.NotNull(store.TryLoad(checkpointPath));
		}

		[Test]
		public void Throttle_UnforcedSaveWithinInterval_IsSkipped()
		{
			string destination = scope.File("data.bin");
			string checkpointPath = CheckpointStore.GetCheckpointPath(destination);

			TransferCheckpoint checkpoint = SampleCheckpoint(destination);

			Assert.IsTrue(store.TrySave(checkpointPath, checkpoint, force: true));

			long firstStamp = new FileInfo(checkpointPath).LastWriteTimeUtc.Ticks;

			// Unforced write inside the throttle window: skipped, file untouched.
			checkpoint.DiscoveryComplete = true; // mark dirty semantically

			Assert.IsFalse(
				store.TrySave(checkpointPath, checkpoint, force: false),
				"second unforced write within the interval must be skipped");

			long secondStamp = new FileInfo(checkpointPath).LastWriteTimeUtc.Ticks;

			Assert.AreEqual(firstStamp, secondStamp, "file untouched by throttled write");

			// The skipped write is therefore not persisted.
			TransferCheckpoint loaded = store.TryLoad(checkpointPath);

			Assert.IsFalse(loaded.DiscoveryComplete, "throttled write never reached disk");
		}

		[Test]
		public void Throttle_ForcedSave_AlwaysWrites()
		{
			string destination = scope.File("data.bin");
			string checkpointPath = CheckpointStore.GetCheckpointPath(destination);

			TransferCheckpoint checkpoint = SampleCheckpoint(destination);

			Assert.IsTrue(store.TrySave(checkpointPath, checkpoint, force: true));

			// Pause/finalize semantics: forced write bypasses the throttle.
			checkpoint.DiscoveryComplete = true;

			Assert.IsTrue(
				store.TrySave(checkpointPath, checkpoint, force: true),
				"forced write inside the interval must still write");

			Assert.IsTrue(store.TryLoad(checkpointPath).DiscoveryComplete);
		}

		[Test]
		public void Throttle_AfterIntervalElapsed_UnforcedSaveWrites()
		{
			var fastStore = new CheckpointStore(new CheckpointJsonSerializer(), minIntervalMs: 50);

			string destination = scope.File("data.bin");
			string checkpointPath = CheckpointStore.GetCheckpointPath(destination);

			TransferCheckpoint checkpoint = SampleCheckpoint(destination);

			Assert.IsTrue(fastStore.TrySave(checkpointPath, checkpoint, force: true));

			Thread.Sleep(80);

			checkpoint.DiscoveryComplete = true;

			Assert.IsTrue(
				fastStore.TrySave(checkpointPath, checkpoint, force: false),
				"unforced write after the interval must write");
		}

		[Test]
		public void TryLoad_CorruptFiles_ReturnNull()
		{
			string truncated = scope.File("truncated" + CheckpointStore.Extension);
			File.WriteAllText(truncated, "{\"version\":2,\"url\":");

			Assert.IsNull(store.TryLoad(truncated), "truncated JSON");

			string wrongVersion = scope.File("v99" + CheckpointStore.Extension);

			TransferCheckpoint sample = SampleCheckpoint(scope.File("data.bin"));
			sample.Version = 99;

			File.WriteAllText(wrongVersion, new CheckpointJsonSerializer().Serialize(sample));

			Assert.IsNull(store.TryLoad(wrongVersion), "version 99");

			string garbage = scope.File("garbage" + CheckpointStore.Extension);
			File.WriteAllText(garbage, "this is not json");

			Assert.IsNull(store.TryLoad(garbage), "garbage");
		}

		[Test]
		public void TrySave_StreamMode_IsRejected()
		{
			TransferCheckpoint checkpoint = SampleCheckpoint(scope.File("data.bin"));
			checkpoint.Mode = EAcquisitionMode.Stream;

			Assert.Throws<InvalidOperationException>(
				() => store.TrySave(scope.File("s" + CheckpointStore.Extension), checkpoint, force: true));
		}

		[Test]
		public void DiscoverPersisted_SurfacesValid_SkipsCorrupt()
		{
			string destination = scope.File("data.bin");

			TransferCheckpoint checkpoint = SampleCheckpoint(destination);

			string checkpointPath = CheckpointStore.GetCheckpointPath(destination);

			Assert.IsTrue(store.TrySave(checkpointPath, checkpoint, force: true));

			string corrupt = scope.File("corrupt" + CheckpointStore.Extension);
			File.WriteAllText(corrupt, "{\"version\":99,");

			var descriptors = store.DiscoverPersisted(scope.DirectoryPath);

			Assert.AreEqual(1, descriptors.Count, "only the valid checkpoint surfaces");

			PersistedTransferDescriptor descriptor = descriptors[0];

			Assert.AreEqual(checkpoint.Url, descriptor.Url);
			Assert.AreEqual(destination, descriptor.DestinationPath);
			Assert.AreEqual(checkpointPath, descriptor.CheckpointPath);
			Assert.AreEqual(EAcquisitionMode.KnownSize, descriptor.Mode);
			Assert.AreEqual(8192, descriptor.TotalBytes);
			Assert.AreEqual(4096, descriptor.BytesWritten, "only written chunks count");
			Assert.AreEqual(0.5f, descriptor.Progress, 0.0001f);
		}

		[Test]
		public void Delete_RemovesFile_ForgetThrottleState()
		{
			string destination = scope.File("data.bin");
			string checkpointPath = CheckpointStore.GetCheckpointPath(destination);

			Assert.IsTrue(store.TrySave(checkpointPath, SampleCheckpoint(destination), force: true));

			store.Delete(checkpointPath);

			Assert.IsFalse(File.Exists(checkpointPath));

			// After a delete, an unforced save must not be throttled by the old stamp.
			Assert.IsTrue(
				store.TrySave(checkpointPath, SampleCheckpoint(destination), force: false),
				"save after delete writes immediately");
		}
	}
}
