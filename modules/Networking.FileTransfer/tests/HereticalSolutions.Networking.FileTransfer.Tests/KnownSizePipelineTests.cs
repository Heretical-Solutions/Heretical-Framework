using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	/// <summary>
	/// S4 tests: KnownSize downloads through the runner actor over the fake
	/// handler — byte-identical across the size/channel matrix, concurrency,
	/// retry, permanent failure, duplicate-destination guard, snapshot
	/// monotonicity and cancel cleanup.
	/// </summary>
	[TestFixture]
	public class KnownSizePipelineTests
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
		public async Task KnownSize_SizeAndChannelMatrix_AllByteIdentical()
		{
			int[] sizes = { 0, 1, 4095, 4096, 4097, 10 * 4096 + 13 };

			int[] channelCounts = { 1, 4, 16 };

			foreach (int size in sizes)
			{
				foreach (int channels in channelCounts)
				{
					byte[] payload = TempScope.Pattern(size);

					var fake = new FakeProtocolHandler(
						payload,
						FakeProtocolHandler.EBehavior.KnownSize);

					FileTransferSettings settings = TransferTestHelpers.CreateSettings(
						chunkSizeBytes: 4096,
						maxChannels: channels);

					string destination = scope.File($"ks-{size}-{channels}.bin");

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

						Assert.AreEqual(
							ETransferStatus.Completed,
							terminal.Status,
							$"size {size}, channels {channels}: {terminal.Error}");

						TransferTestHelpers.AssertFileIdentical(payload, destination);
					}
				}
			}
		}

		[Test]
		public async Task ConcurrentJobs_AllCompleteWithoutCrossTalk()
		{
			const int jobCount = 8;

			var fakes = new FakeProtocolHandler[jobCount];

			var payloads = new byte[jobCount][];

			for (int i = 0; i < jobCount; i++)
			{
				payloads[i] = TempScope.Pattern(20_000 + i * 7);

				// XOR each payload with a per-job marker so cross-talk is visible.
				for (int b = 0; b < payloads[i].Length; b++)
					payloads[i][b] ^= (byte)(i + 1);

				fakes[i] = new FakeProtocolHandler(
					payloads[i],
					FakeProtocolHandler.EBehavior.KnownSize)
				{
					// Every fake claims http URLs, so scope each to its own
					// job URL — otherwise all jobs resolve to fakes[0] and
					// download its payload (cross-talk).
					UrlClaimPrefix = $"http://fake.test/job-{i}.bin"
				};
			}

			FileTransferSettings settings = TransferTestHelpers.CreateSettings();

			var handlers = new IProtocolHandler[jobCount];

			Array.Copy(fakes, handlers, jobCount);

			string[] destinations = new string[jobCount];

			string[] jobIds = new string[jobCount];

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, handlers))
			{
				for (int i = 0; i < jobCount; i++)
				{
					destinations[i] = scope.File($"concurrent-{i}.bin");

					jobIds[i] = await client.BeginAsync(
						new TransferRequest
						{
							Url = $"http://fake.test/job-{i}.bin",
							DestinationPath = destinations[i]
						});
				}

				for (int i = 0; i < jobCount; i++)
				{
					TransferSnapshot terminal =
						await TransferTestHelpers.AwaitTerminalAsync(client, jobIds[i]);

					Assert.AreEqual(ETransferStatus.Completed, terminal.Status, terminal.Error);

					TransferTestHelpers.AssertFileIdentical(payloads[i], destinations[i]);
				}
			}
		}

		[Test]
		public async Task RetryableChunkFaults_AreRetriedAndComplete()
		{
			byte[] payload = TempScope.Pattern(3 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize);

			// First three fetches fail retryably (socket reset analogue).
			for (int i = 0; i < 3; i++)
			{
				fake.FaultOnFetches.Add(
					new System.Collections.Generic.KeyValuePair<int, Exception>(
						i,
						new System.Net.Sockets.SocketException(
							(int)System.Net.Sockets.SocketError.ConnectionReset)));
			}

			FileTransferSettings settings = TransferTestHelpers.CreateSettings();

			string destination = scope.File("retry.bin");

			using (TransferClient client =
				TransferTestHelpers.CreateClientFastRetry(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				TransferSnapshot terminal =
					await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				Assert.AreEqual(ETransferStatus.Completed, terminal.Status, terminal.Error);

				TransferTestHelpers.AssertFileIdentical(payload, destination);

				// The retried chunk was re-fetched (fetch count > chunk count).
				Assert.Greater(
					fake.FetchLog().Count,
					3,
					"retries must re-issue the fetch");
			}
		}

		[Test]
		public async Task PermanentChunkFailure_FailsJob_KeepsCheckpoint()
		{
			byte[] payload = TempScope.Pattern(2 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize);

			// Retry budget 3 → the 4th failure (ordinal 0..3 on one chunk's
			// retries interleaved with other chunks) — use a fatal exception to
			// fail immediately (§8: fatal is immediate).
			fake.FaultOnFetches.Add(
				new System.Collections.Generic.KeyValuePair<int, Exception>(
					1,
					new HttpStatusException(404, "Not Found", TransferTestHelpers.FakeUrl)));

			FileTransferSettings settings = TransferTestHelpers.CreateSettings();

			string destination = scope.File("fatal.bin");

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

				Assert.AreEqual(ETransferStatus.Failed, terminal.Status);

				Assert.IsNotNull(terminal.Error);

				// Failed jobs keep their checkpoint for inspection/resume (§5).
				Assert.IsTrue(
					File.Exists(CheckpointStore.GetCheckpointPath(destination)),
					"failed job must keep its checkpoint");
			}
		}

		[Test]
		public async Task RetryableExhaustion_FailsJob()
		{
			byte[] payload = TempScope.Pattern(4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize);

			// Every fetch of the single chunk fails retryably → budget (3)
			// exhausts → job fails (permanent failure beats silent corruption).
			for (int i = 0; i <= 3; i++)
			{
				fake.FaultOnFetches.Add(
					new System.Collections.Generic.KeyValuePair<int, Exception>(
						i,
						new System.Net.Sockets.SocketException(
							(int)System.Net.Sockets.SocketError.ConnectionReset)));
			}

			FileTransferSettings settings = TransferTestHelpers.CreateSettings();

			string destination = scope.File("exhaust.bin");

			using (TransferClient client =
				TransferTestHelpers.CreateClientFastRetry(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				TransferSnapshot terminal =
					await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				Assert.AreEqual(ETransferStatus.Failed, terminal.Status);

				Assert.AreEqual(4, fake.FetchLog().Count, "1 initial + 3 retries");
			}
		}

		[Test]
		public async Task CancelMidDownload_LeavesCleanDeletableState()
		{
			byte[] payload = TempScope.Pattern(64 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize)
			{
				LatencyMs = 5
			};

			FileTransferSettings settings = TransferTestHelpers.CreateSettings();

			string destination = scope.File("cancel.bin");

			// Deterministic mid-download point: once half the payload is
			// written, fetches park until released — the job cannot complete
			// before the cancel lands under any host scheduling cadence
			// (standalone thread pool vs frame-pumped Unity EditMode pump,
			// where the snapshot-polling wait below can otherwise lag a job
			// that already finished; cancelling a terminal job is a no-op
			// that deletes nothing).
			fake.PauseGateThresholdBytes = payload.Length / 2;

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				// Wait until ~half the bytes are in. The gate's own counter is
				// the wait signal — it cannot lag the gate (a snapshot poll can).
				await TransferTestHelpers.WaitForFakeBytesAsync(fake, payload.Length / 2);

				Assert.IsTrue(await client.CancelAsync(jobId, deletePartialFile: true));

				TransferSnapshot terminal =
					await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				Assert.AreEqual(ETransferStatus.Cancelled, terminal.Status);

				// Cancel with delete removes the partial AND the checkpoint.
				Assert.IsFalse(File.Exists(destination), "partial must be deleted");

				Assert.IsFalse(
					File.Exists(CheckpointStore.GetCheckpointPath(destination)),
					"checkpoint must be deleted");

				// The fresh download below runs ungated.
				fake.PauseGateThresholdBytes = -1;

				// A fresh download to the same destination works afterwards.
				string newJobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				TransferSnapshot newTerminal =
					await TransferTestHelpers.AwaitTerminalAsync(client, newJobId);

				Assert.AreEqual(ETransferStatus.Completed, newTerminal.Status);
			}
		}

		[Test]
		public async Task DuplicateDestination_IsRejectedClearly()
		{
			byte[] payload = TempScope.Pattern(64 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize)
			{
				LatencyMs = 10
			};

			FileTransferSettings settings = TransferTestHelpers.CreateSettings();

			string destination = scope.File("dup.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				InvalidOperationException error =
					await TransferTestHelpers.AssertThrowsAsync<InvalidOperationException>(
						async () => await client.BeginAsync(
							new TransferRequest
							{
								Url = TransferTestHelpers.FakeUrl,
								DestinationPath = destination
							}),
						"already active");

				await client.CancelAsync(jobId);

				await TransferTestHelpers.AwaitTerminalAsync(client, jobId);
			}
		}

		[Test]
		public async Task SnapshotStream_StatusesMonotonic_BytesMonotonic()
		{
			byte[] payload = TempScope.Pattern(10 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize);

			FileTransferSettings settings = TransferTestHelpers.CreateSettings();

			string destination = scope.File("snapshots.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				var snapshots = TransferTestHelpers.CollectSnapshots(client);

				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				var collected = TransferTestHelpers.CopyOf(snapshots);

				Assert.GreaterOrEqual(collected.Count, 3, "Probing + Downloading + Completed");

				// Statuses must be monotonic per the §5 state machine rank.
				int lastRank = -1;

				long lastBytes = -1;

				foreach (TransferSnapshot snapshot in collected)
				{
					int rank = StatusRank(snapshot.Status);

					Assert.GreaterOrEqual(rank, lastRank, $"status regression at {snapshot.Status}");

					lastRank = rank;

					if (snapshot.Status != ETransferStatus.Completed)
					{
						Assert.GreaterOrEqual(
							snapshot.BytesDownloaded,
							lastBytes,
							"byte counter regression");

						lastBytes = snapshot.BytesDownloaded;
					}
				}

				Assert.AreEqual(ETransferStatus.Completed, collected[collected.Count - 1].Status);
			}
		}

		[Test]
		public async Task BeginAsync_FatalProbeError_Throws()
		{
			var fake = new FakeProtocolHandler(
				TempScope.Pattern(100),
				FakeProtocolHandler.EBehavior.KnownSize)
			{
				FailProbeOnOrdinal = 0
			};

			FileTransferSettings settings = TransferTestHelpers.CreateSettings();

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				// NOTE: Assert.ThrowsAsync synchronously blocks the calling
				// thread; under the Unity EditMode async-test pump that wedges
				// the editor. Await via the helper instead.
				InvalidOperationException error =
					await TransferTestHelpers.AssertThrowsAsync<InvalidOperationException>(
						async () => await client.BeginAsync(
							new TransferRequest
							{
								Url = TransferTestHelpers.FakeUrl,
								DestinationPath = scope.File("probe-fail.bin")
							}),
						"Probe failed");
			}
		}

		private static int StatusRank(ETransferStatus status)
		{
			switch (status)
			{
				case ETransferStatus.Queued: return 0;
				case ETransferStatus.Probing: return 1;
				case ETransferStatus.Downloading: return 2;
				case ETransferStatus.Paused: return 2; // alternates with Downloading
				case ETransferStatus.Finalizing: return 3;
				case ETransferStatus.Verifying: return 4;
				case ETransferStatus.Completed: return 5;
				case ETransferStatus.Failed: return 6;
				case ETransferStatus.Cancelled: return 6;
				default: return -1;
			}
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
