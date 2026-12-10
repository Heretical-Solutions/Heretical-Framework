using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	/// <summary>
	/// S7 tests: pause / resume / cancel per D4 (abort-on-pause — partial
	/// chunks discarded, never checkpointed; resume re-fetches aborted ranges;
	/// cancel works from any state and is immediate).
	/// </summary>
	[TestFixture]
	public class ControlTests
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
		public async Task PauseResume_NeverRefetchesWrittenChunks()
		{
			byte[] payload = TempScope.Pattern(16 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize)
			{
				LatencyMs = 5
			};

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 1);

			string destination = scope.File("pause.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				// Let roughly half the chunks complete.
				await WaitForBytesAsync(client, jobId, payload.Length / 4);

				Assert.IsTrue(await client.PauseAsync(jobId));

				TransferSnapshot paused =
					await TransferTestHelpers.AwaitStatusAsync(client, jobId, ETransferStatus.Paused);

				var writtenBefore = fake.FetchLog()
					.Where(r => IsWrittenChunk(paused, r.Start))
					.ToList();

				Assert.IsTrue(await client.ResumeAsync(jobId));

				TransferSnapshot terminal =
					await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				Assert.AreEqual(ETransferStatus.Completed, terminal.Status, terminal.Error);

				TransferTestHelpers.AssertFileIdentical(payload, destination);

				// No chunk that was Written at pause time may be re-fetched.
				foreach ((long start, long end) in writtenBefore)
				{
					int fetches = fake.FetchLog().Count(r => r.Start == start);

					Assert.AreEqual(1, fetches,
						$"written chunk {start}-{end} was re-fetched after resume");
				}
			}
		}

		[Test]
		public async Task PauseResume_ByteIdenticalToUninterrupted()
		{
			byte[] payload = TempScope.Pattern(8 * 4096);

			// Interrupted run: pause at ~50 %, resume.
			var interruptedFake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize)
			{
				LatencyMs = 5
			};

			// Deterministic pause point: once a quarter of the payload is
			// written, fetches park until released — the job cannot complete
			// before the pause is issued under any host scheduling cadence
			// (standalone thread pool vs frame-pumped Unity EditMode pump).
			interruptedFake.PauseGateThresholdBytes = payload.Length / 4;

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 2);

			string interruptedDestination = scope.File("interrupted.bin");

			using (TransferClient client =
				TransferTestHelpers.CreateClient(settings, interruptedFake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = interruptedDestination
					});

				// The gate's own signal — cannot lag the gate (a snapshot poll can).
				await TransferTestHelpers.WaitForFakeBytesAsync(
					interruptedFake,
					payload.Length / 4);

				Assert.IsTrue(await client.PauseAsync(jobId));

				await TransferTestHelpers.AwaitStatusAsync(client, jobId, ETransferStatus.Paused);

				interruptedFake.ReleasePauseGate(); // let the resumed fetches through

				Assert.IsTrue(await client.ResumeAsync(jobId));

				TransferSnapshot terminal =
					await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				Assert.AreEqual(ETransferStatus.Completed, terminal.Status, terminal.Error);
			}

			// Uninterrupted reference run.
			var plainFake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize);

			string plainDestination = scope.File("plain.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, plainFake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = plainDestination
					});

				await TransferTestHelpers.AwaitTerminalAsync(client, jobId);
			}

			// Byte-identical (both equal the payload — pause corrupted nothing).
			TransferTestHelpers.AssertFileIdentical(payload, interruptedDestination);

			TransferTestHelpers.AssertFileIdentical(payload, plainDestination);
		}

		[Test]
		public async Task PauseLatency_BoundedByInFlightChunks()
		{
			byte[] payload = TempScope.Pattern(64 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize)
			{
				LatencyMs = 50 // each chunk takes ≥ 50 ms
			};

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 2);

			string destination = scope.File("latency.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				// Wait until at least one chunk is in flight.
				await WaitForBytesAsync(client, jobId, 1);

				var started = DateTime.UtcNow;

				Assert.IsTrue(await client.PauseAsync(jobId));

				TransferSnapshot paused =
					await TransferTestHelpers.AwaitStatusAsync(client, jobId, ETransferStatus.Paused);

				TimeSpan latency = DateTime.UtcNow - started;

				// D4: pause aborts in-flight fetches — the acknowledgment must
				// arrive within the slowest in-flight chunk, not the whole job.
				Assert.Less(
					latency.TotalSeconds,
					2.5,
					$"pause latency {latency} is not bounded by in-flight chunks");

				Assert.AreEqual(ETransferStatus.Paused, paused.Status);

				await client.CancelAsync(jobId);
			}
		}

		[Test]
		public async Task CancelWhilePaused_CleansUp()
		{
			byte[] payload = TempScope.Pattern(16 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize)
			{
				LatencyMs = 5
			};

			// Deterministic mid-download point: once a quarter of the payload
			// is written, fetches park until released — the job cannot complete
			// before the pause/cancel land under any host scheduling cadence
			// (standalone thread pool vs frame-pumped Unity EditMode pump,
			// where the snapshot-polling wait below can otherwise lag a job
			// that already finished).
			fake.PauseGateThresholdBytes = payload.Length / 4;

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 1);

			string destination = scope.File("cancel-paused.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				// The gate's own signal — cannot lag the gate (a snapshot poll can).
				await TransferTestHelpers.WaitForFakeBytesAsync(fake, payload.Length / 4);

				Assert.IsTrue(await client.PauseAsync(jobId));

				await TransferTestHelpers.AwaitStatusAsync(client, jobId, ETransferStatus.Paused);

				Assert.IsTrue(await client.CancelAsync(jobId, deletePartialFile: true));

				TransferSnapshot terminal =
					await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				Assert.AreEqual(ETransferStatus.Cancelled, terminal.Status);

				Assert.IsFalse(File.Exists(destination));
			}
		}

		[Test]
		public async Task Commands_InIllegalStates_AreSafeNoOps()
		{
			byte[] payload = TempScope.Pattern(4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize);

			FileTransferSettings settings = TransferTestHelpers.CreateSettings();

			string destination = scope.File("noops.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				// Resume while Downloading: no-op.
				Assert.IsFalse(await client.ResumeAsync(jobId));

				TransferSnapshot terminal =
					await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				Assert.AreEqual(ETransferStatus.Completed, terminal.Status);

				// Everything on a terminal job: safe no-ops.
				Assert.IsFalse(await client.PauseAsync(jobId));

				Assert.IsFalse(await client.ResumeAsync(jobId));

				Assert.IsFalse(await client.CancelAsync(jobId));

				// Unknown job ids: false, no exception.
				Assert.IsFalse(await client.PauseAsync("nope"));

				Assert.IsFalse(await client.ResumeAsync("nope"));

				Assert.IsFalse(await client.CancelAsync("nope"));

				Assert.IsNull(client.GetSnapshot("nope"));
			}
		}

		[Test]
		public async Task ResumeCompletedJob_NoStateChange()
		{
			byte[] payload = TempScope.Pattern(4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize);

			FileTransferSettings settings = TransferTestHelpers.CreateSettings();

			string destination = scope.File("resume-done.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				Assert.IsFalse(await client.ResumeAsync(jobId));

				Assert.AreEqual(
					ETransferStatus.Completed,
					client.GetSnapshot(jobId).Status);
			}
		}

		[Test]
		public async Task CancelKeepPartial_LeavesCheckpointForResume()
		{
			byte[] payload = TempScope.Pattern(8 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize)
			{
				LatencyMs = 5
			};

			// Deterministic mid-download point: once a quarter of the payload
			// is written, fetches park until released — the job cannot complete
			// before the cancel lands under any host scheduling cadence
			// (standalone thread pool vs frame-pumped Unity EditMode pump,
			// where the snapshot-polling wait below can otherwise lag a job
			// that already finished; a completed job has no checkpoint left
			// to keep).
			fake.PauseGateThresholdBytes = payload.Length / 4;

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 1);

			string destination = scope.File("keep.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				// The gate's own signal — cannot lag the gate (a snapshot poll can).
				await TransferTestHelpers.WaitForFakeBytesAsync(fake, payload.Length / 4);

				Assert.IsTrue(await client.CancelAsync(jobId, deletePartialFile: false));

				TransferSnapshot terminal =
					await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				Assert.AreEqual(ETransferStatus.Cancelled, terminal.Status);

				// Kept partial + checkpoint (discoverable for a later resume).
				Assert.IsTrue(File.Exists(destination));

				Assert.IsTrue(File.Exists(CheckpointStore.GetCheckpointPath(destination)));
			}
		}

		private static bool IsWrittenChunk(TransferSnapshot snapshot, long start)
		{
			// Chunk size is fixed for these tests.
			const long chunkSize = 4096;

			long index = start / chunkSize;

			return index < snapshot.ChunkMap.Count
				&& snapshot.ChunkMap[(int)index] == EChunkState.Written;
		}

		private static async Task WaitForBytesAsync(
			TransferClient client,
			string jobId,
			long threshold)
		{
			DateTime deadline = DateTime.UtcNow + TransferTestHelpers.DefaultTimeout;

			while (DateTime.UtcNow < deadline)
			{
				TransferSnapshot snapshot = client.GetSnapshot(jobId);

				if (snapshot != null && snapshot.BytesDownloaded >= threshold)
					return;

				if (snapshot != null && TransferTestHelpers.IsTerminal(snapshot.Status))
					return;

				await Task.Delay(5);
			}
		}
	}
}
