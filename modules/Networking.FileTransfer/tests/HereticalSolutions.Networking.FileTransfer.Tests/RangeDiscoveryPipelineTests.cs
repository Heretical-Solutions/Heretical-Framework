using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	/// <summary>
	/// S5 tests: the RangeDiscovery speculative window over the fake handler —
	/// both terminator paths (short read / 416), the overshoot bound, the
	/// progress flip from indeterminate to determinate, and the chunk map
	/// growth-then-settle.
	/// </summary>
	[TestFixture]
	public class RangeDiscoveryPipelineTests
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
		public async Task RangeDiscovery_ShortReadTerminator_ByteIdentical()
		{
			// Payload not aligned to the chunk size: the final chunk short-reads.
			byte[] payload = TempScope.Pattern(2 * 4096 + 100);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.RangeDiscovery);

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 1);

			string destination = scope.File("rd-short.bin");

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

				Assert.AreEqual(payload.Length, terminal.TotalBytes);

				TransferTestHelpers.AssertFileIdentical(payload, destination);
			}
		}

		[Test]
		public async Task RangeDiscovery_AlignedTerminatorVia416_ByteIdentical()
		{
			// Payload aligned to the chunk size: only a 416 past EOF terminates.
			byte[] payload = TempScope.Pattern(2 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.RangeDiscovery);

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 1);

			string destination = scope.File("rd-416.bin");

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

				Assert.AreEqual(payload.Length, terminal.TotalBytes);

				TransferTestHelpers.AssertFileIdentical(payload, destination);
			}
		}

		[Test]
		public async Task RangeDiscovery_OvershootBound_Respected()
		{
			byte[] payload = TempScope.Pattern(3 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.RangeDiscovery);

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 4);

			string destination = scope.File("rd-overshoot.bin");

			using (TransferClient client = TransferTestHelpers.CreateClient(settings, fake))
			{
				string jobId = await client.BeginAsync(
					new TransferRequest
					{
						Url = TransferTestHelpers.FakeUrl,
						DestinationPath = destination
					});

				await TransferTestHelpers.AwaitTerminalAsync(client, jobId);

				// Bounded overshoot: at most MaxChannels − 1 requests past EOF
				// (spec §4.2 / R3). Requests starting at or past the payload
				// end are overshoot.
				int overshoot = fake.FetchLog().Count(entry => entry.Start >= payload.Length);

				Assert.LessOrEqual(
					overshoot,
					settings.MaxChannels - 1,
					$"overshoot requests {overshoot} must be ≤ MaxChannels − 1");
			}
		}

		[Test]
		public async Task RangeDiscovery_ProgressFlipsFromIndeterminateAtTerminator()
		{
			byte[] payload = TempScope.Pattern(3 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.RangeDiscovery);

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 2);

			string destination = scope.File("rd-progress.bin");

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

				// Before the terminator: indeterminate (−1); after: true ratio.
				Assert.IsTrue(
					collected.Any(s => s.Progress < 0f),
					"expected an indeterminate progress snapshot before the terminator");

				TransferSnapshot final = collected[collected.Count - 1];

				Assert.AreEqual(1f, final.Progress);

				Assert.AreEqual(payload.Length, final.TotalBytes);

				Assert.IsTrue(final.Resumable, "RangeDiscovery is resumable");
			}
		}

		[Test]
		public async Task RangeDiscovery_ChunkMapGrowsThenSettles()
		{
			byte[] payload = TempScope.Pattern(3 * 4096);

			var fake = new FakeProtocolHandler(
				payload,
				FakeProtocolHandler.EBehavior.RangeDiscovery);

			FileTransferSettings settings = TransferTestHelpers.CreateSettings(maxChannels: 2);

			string destination = scope.File("rd-map.bin");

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

				var collected = TransferTestHelpers.CopyOf(snapshots);

				int maxChunks = collected.Max(s => s.ChunksTotal);

				Assert.GreaterOrEqual(
					maxChunks,
					3,
					"the speculative map must grow beyond the real chunk count");

				// After the terminator the map settles at exactly the real count.
				Assert.AreEqual(3, terminal.ChunksTotal);

				Assert.AreEqual(3, terminal.ChunksWritten);
			}
		}
	}
}
