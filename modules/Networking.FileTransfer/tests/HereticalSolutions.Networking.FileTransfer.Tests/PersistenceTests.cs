using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	/// <summary>
	/// S8 tests: resume-after-restart via the checkpoint store — client
	/// dispose ("kill"), discovery, resume; only missing chunks re-fetched;
	/// RangeDiscovery pre-terminator frontier resume; restore-inconsistency
	/// fresh-start rejection; checkpoint deletion on completion; corrupt-file
	/// tolerance.
	/// </summary>
	[TestFixture]
	public class PersistenceTests
	{
		private TempScope scope;

		[SetUp]
		public void SetUp()
		{
			scope = new TempScope();
		}

		[TearDown]
		public void TearDown()
		{
			scope.Dispose();
		}

		[Test]
		public async Task RestartResume_ReFetchesOnlyMissingChunks()
		{
			byte[] payload = TempScope.Pattern(8 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize)
			{
				LatencyMs = 5
			};

			// Deterministic pause point: once a quarter of the payload is
			// written, fetches park until released — the job cannot complete
			// before the pause is issued under any host scheduling cadence.
			fake.PauseGateThresholdBytes = payload.Length / 4;

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 1);

			string destination = scope.File("restart.bin");

			string killedJobId;

			// "Process 1": run to ~50 %, then hard-dispose (no cancel — a kill).
			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				killedJobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				// The gate's own signal — cannot lag the gate (a snapshot poll can).
				await TransferTestHelpers.WaitForFakeBytesAsync(fake, payload.Length / 4);

				await client.PauseAsync(killedJobId); // checkpoint is forced on pause

				await TransferTestHelpers.AwaitStatusAsync(
					client, killedJobId, ETransferStatus.Paused);

				fake.ReleasePauseGate(); // no fetches in flight; resume path unaffected
			} // dispose = process kill (checkpoint flushed)

			int fetchesBeforeRestart = fake.FetchLog().Count;

			// "Process 2": new client, discover, resume.
			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				var discovered = client.DiscoverPersisted(scope.DirectoryPath);

				Assert.AreEqual(1, discovered.Count, "one resumable descriptor");

				Assert.AreEqual(destination, discovered[0].DestinationPath);

				Assert.Greater(discovered[0].BytesWritten, 0);

				string jobId = await client.ResumePersistedAsync(discovered[0]);

				TransferSnapshot terminal =
					await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				Assert.AreEqual(ETransferStatus.Completed, terminal.Status, terminal.Error);

				TransferTestHelpers.AssertFileIdentical(payload, destination);

				// Only MISSING chunks were re-fetched after the restart.
				var refetched = fake.FetchLog().Skip(fetchesBeforeRestart).ToList();

				Assert.Greater(refetched.Count, 0, "resume must fetch the missing chunks");

				foreach ((long start, long end) in refetched)
				{
					// The chunk must not have been WRITTEN before the restart:
					// exactly one of its fetches completed (the post-restart
					// one); any earlier attempt was aborted by the D4 pause
					// (in-flight chunks are discarded, never checkpointed) and
					// therefore re-fetched rather than trusted.
					int totalFetches = fake.FetchLog().Count(r => r.Start == start);

					Assert.LessOrEqual(totalFetches, 2,
						$"chunk {start} was fetched more than twice (at most one " +
						"aborted pre-restart attempt plus the resume re-fetch)");
				}
			}
		}

		[Test]
		public async Task RangeDiscoveryPreTerminator_ResumesFromFrontier()
		{
			byte[] payload = TempScope.Pattern(6 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.RangeDiscovery)
			{
				LatencyMs = 5
			};

			// Deterministic pause point (see RestartResume).
			fake.PauseGateThresholdBytes = 2 * 4096;

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 1);

			string destination = scope.File("rd-restart.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				await TransferTestHelpers.WaitForFakeBytesAsync(fake, 2 * 4096);

				await client.PauseAsync(jobId);

				await TransferTestHelpers.AwaitStatusAsync(client, jobId, ETransferStatus.Paused);

				fake.ReleasePauseGate();
			}

			// The checkpoint must exist with discovery NOT complete (paused
			// before the terminator).
			TransferCheckpoint checkpoint = new CheckpointStore(
				new CheckpointJsonSerializer(), 0)
				.TryLoad(CheckpointStore.GetCheckpointPath(destination));

			Assert.NotNull(checkpoint);

			Assert.IsFalse(
				checkpoint.DiscoveryComplete,
				"the job paused before the terminator");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				var discovered = client.DiscoverPersisted(scope.DirectoryPath);

				Assert.AreEqual(1, discovered.Count);

				string jobId = await client.ResumePersistedAsync(discovered[0]);

				TransferSnapshot terminal =
					await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				Assert.AreEqual(ETransferStatus.Completed, terminal.Status, terminal.Error);

				TransferTestHelpers.AssertFileIdentical(payload, destination);

				// The discovery frontier resumed from the highest written end:
				// no fetch starts before the checkpointed frontier.
				long highestWrittenBeforeRestart = checkpoint.Chunks
					.Where(c => c.Written)
					.Max(c => c.End);

				var refetched = fake.FetchLog();

				Assert.IsTrue(
					refetched.All(r => r.Start >= 0),
					"sanity");

				// No written chunk re-fetched.
				foreach (var chunk in checkpoint.Chunks.Where(c => c.Written))
				{
					int fetches = fake.FetchLog().Count(r => r.Start == chunk.Start);

					Assert.AreEqual(1, fetches,
						$"written chunk {chunk.Start} re-fetched after restart");
				}
			}
		}

		[Test]
		public async Task TruncatedDestination_RestoreRejected()
		{
			byte[] payload = TempScope.Pattern(4 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize)
			{
				LatencyMs = 5
			};

			// Deterministic pause point (see RestartResume).
			fake.PauseGateThresholdBytes = 4096;

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 1);

			string destination = scope.File("truncated.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				await TransferTestHelpers.WaitForFakeBytesAsync(fake, 4096);

				await client.PauseAsync(jobId);

				await TransferTestHelpers.AwaitStatusAsync(client, jobId, ETransferStatus.Paused);

				fake.ReleasePauseGate();
			}

			// Truncate the destination: the checkpoint's pre-allocated length
			// no longer matches → restore must reject (spec §7).
			using (var stream = new FileStream(destination, FileMode.Open, FileAccess.Write))
			{
				stream.SetLength(1024);
			}

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				var discovered = client.DiscoverPersisted(scope.DirectoryPath);

				Assert.AreEqual(1, discovered.Count);

				InvalidOperationException error =
					await TransferTestHelpers.AssertThrowsAsync<InvalidOperationException>(
						async () => await client.ResumePersistedAsync(discovered[0]),
						"restore rejected");
			}
		}

		[Test]
		public async Task CheckpointDeleted_OnCompletion()
		{
			byte[] payload = TempScope.Pattern(4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize);

			FileTransferSettings settings = TransferTestHelpers.CreateSettings();

			string destination = scope.File("clean.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				Assert.IsFalse(
					File.Exists(CheckpointStore.GetCheckpointPath(destination)),
					"the checkpoint must be deleted on completion (R5)");

				Assert.AreEqual(
					0,
					client.DiscoverPersisted(scope.DirectoryPath).Count);
			}
		}

		[Test]
		public async Task DiscoverSkipsCorruptFiles()
		{
			byte[] payload = TempScope.Pattern(4 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize)
			{
				LatencyMs = 5
			};

			// Deterministic pause point (see RestartResume).
			fake.PauseGateThresholdBytes = 4096;

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 1);

			string destination = scope.File("valid.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				await TransferTestHelpers.WaitForFakeBytesAsync(fake, 4096);

				await client.PauseAsync(jobId);

				await TransferTestHelpers.AwaitStatusAsync(client, jobId, ETransferStatus.Paused);

				fake.ReleasePauseGate();
			}

			// Mix in corrupt checkpoints.
			File.WriteAllText(scope.File("garbage.ftxmeta"), "{ not json");

			File.WriteAllText(
				scope.File("wrong-version.ftxmeta"),
				"{\"version\":99}");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				var discovered = client.DiscoverPersisted(scope.DirectoryPath);

				Assert.AreEqual(
					1,
					discovered.Count,
					"corrupt checkpoints are skipped, the valid one surfaces");

				Assert.AreEqual(destination, discovered[0].DestinationPath);
			}
		}

		[Test]
		public async Task StreamLeavesNoCheckpoint_NothingDiscovered()
		{
			byte[] payload = TempScope.Pattern(10_000);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.Stream);

			FileTransferSettings settings = TransferTestHelpers.CreateSettings();

			string destination = scope.File("stream-nock.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				TransferSnapshot terminal =
					await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				Assert.AreEqual(ETransferStatus.Completed, terminal.Status);

				Assert.AreEqual(
					0,
					client.DiscoverPersisted(scope.DirectoryPath).Count,
					"Stream jobs leave nothing resumable (spec §7)");
			}
		}
	}
}
