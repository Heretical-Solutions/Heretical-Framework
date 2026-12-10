using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	/// <summary>
	/// S6 tests: the Stream pipeline (chunked-200 download, fallback guard)
	/// and the mid-download 200 switch (exactly one escalation, byte-identical
	/// result).
	/// </summary>
	[TestFixture]
	public class StreamPipelineTests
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
		public async Task Stream_Chunked200NoLength_ByteIdentical_NoCheckpoint()
		{
			byte[] payload = TempScope.Pattern(70_000);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.Stream);

			FileTransferSettings settings = TransferTestHelpers.CreateSettings();

			string destination = scope.File("stream.bin");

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

				Assert.AreEqual(ETransferStatus.Completed, terminal.Status, terminal.Error);

				Assert.AreEqual(EAcquisitionMode.Stream, terminal.Mode);

				Assert.AreEqual(payload.Length, terminal.TotalBytes);

				Assert.IsFalse(terminal.Resumable, "Stream is never resumable");

				TransferTestHelpers.AssertFileIdentical(payload, destination);

				// Stream jobs never write a checkpoint (spec §7).
				Assert.IsFalse(
					File.Exists(CheckpointStore.GetCheckpointPath(destination)));
			}
		}

		[Test]
		public async Task Stream_DisallowedFallback_BeginFailsFast()
		{
			var fake = new FakeProtocolHandler(
				TempScope.Pattern(1024),
				FakeProtocolHandler.EBehavior.Stream);

			FileTransferSettings settings = TransferTestHelpers.CreateSettings();

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				InvalidOperationException error =
					await TransferTestHelpers.AssertThrowsAsync<InvalidOperationException>(
						async () => await client.BeginAsync(
							new TransferRequest
							{
								Url = TransferTestHelpers.FakeUrl,
								DestinationPath = scope.File("no-stream.bin"),
								AllowStreamFallback = false
							}),
						"AllowStreamFallback");
			}
		}

		[Test]
		public async Task MidDownload200_SwitchesExactlyOnce_ByteIdentical()
		{
			byte[] payload = TempScope.Pattern(4 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.KnownSize)
			{
				// The second ranged fetch answers 200 (server stopped honoring
				// Range mid-download).
				FullContentOnFetch = 1
			};

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 2);

			string destination = scope.File("switch.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				var snapshots = TransferTestHelpers.CollectSnapshots(client);

				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				TransferSnapshot terminal =
					await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				Assert.AreEqual(ETransferStatus.Completed, terminal.Status, terminal.Error);

				Assert.AreEqual(EAcquisitionMode.Stream, terminal.Mode);

				TransferTestHelpers.AssertFileIdentical(payload, destination);

				// Exactly one escalation: after the switch, one body copy ran
				// (a double switch would fail or restart the body).
				int bodyRequests = 0;

				foreach (var entry in fake.Log)
				{
					if (entry.Kind == FakeProtocolHandler.ERequestKind.Body)
						bodyRequests++;
				}

				Assert.AreEqual(1, bodyRequests, "exactly one Stream body copy");
			}
		}

		[Test]
		public async Task Loopback_Chunked200NoLength_DownloadsByteIdentical()
		{
			using (LoopbackServer server = LoopbackServer.TryStart(
				LoopbackServer.EBehavior.Chunked200NoLength, 70_000))
			{
				if (server == null)
					Assert.Inconclusive("HttpListener unavailable on this host.");

				FileTransferSettings settings = TransferTestHelpers.CreateSettings();

				string destination = scope.File("loopback-stream.bin");

				using (TransferClient client = TransferTestHelpers.CreateClient(settings))
				{
					string jobId = await client.BeginAsync(
						new TransferRequest
						{
							Url = server.Url,
							DestinationPath = destination
						});

					TransferSnapshot terminal =
						await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

					Assert.AreEqual(ETransferStatus.Completed, terminal.Status, terminal.Error);

					TransferTestHelpers.AssertFileIdentical(server.Payload, destination);
				}
			}
		}

		[Test]
		public async Task Loopback_MisconfiguredRange_SwitchesMidDownload()
		{
			using (LoopbackServer server = LoopbackServer.TryStart(
				LoopbackServer.EBehavior.MisconfiguredRange, 24 * 1024))
			{
				if (server == null)
					Assert.Inconclusive("HttpListener unavailable on this host.");

				FileTransferSettings settings = TransferTestHelpers.CreateSettings();

				string destination = scope.File("loopback-switch.bin");

				using (TransferClient client = TransferTestHelpers.CreateClient(settings))
				{
					string jobId = await client.BeginAsync(
						new TransferRequest
						{
							Url = server.Url,
							DestinationPath = destination
						});

					TransferSnapshot terminal =
						await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

					Assert.AreEqual(ETransferStatus.Completed, terminal.Status, terminal.Error);

					Assert.AreEqual(EAcquisitionMode.Stream, terminal.Mode);

					TransferTestHelpers.AssertFileIdentical(server.Payload, destination);
				}
			}
		}
	}
}
