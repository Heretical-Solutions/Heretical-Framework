using System;
using System.IO;
using System.Threading;

using HereticalSolutions.AssetPipeline.Archives;
using HereticalSolutions.AssetPipeline.Remote;

using HereticalSolutions.Networking.FileTransfer;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Remote.Tests
{
	/// <summary>
	/// Remote archive source tests: URI locators, cache-first mounts,
	/// corrupt-cache refetch, resume-after-restart, cancel/failure handles and
	/// cache-index persistence. Loopback integration over
	/// <see cref="RemoteArchiveTestServer"/>; skips gracefully when
	/// <c>HttpListener</c> is unavailable.
	/// </summary>
	[TestFixture]
	public class RemoteArchiveSourceTests
	{
		private string _tempRoot;

		[SetUp]
		public void SetUp()
		{
			_tempRoot = Path.Combine(
				Path.GetTempPath(),
				"ap3-remote-tests-" + Guid.NewGuid().ToString("N"));

			Directory.CreateDirectory(_tempRoot);
		}

		[TearDown]
		public void TearDown()
		{
			try
			{
				if (Directory.Exists(_tempRoot))
					Directory.Delete(_tempRoot, true);
			}
			catch
			{
				// Best-effort cleanup.
			}
		}

		// ------------------------------------------------------------------
		// URI-form ArchiveLocator (additive extension)
		// ------------------------------------------------------------------

		[Test]
		public void ArchiveLocator_FromUri_ParsesHttpAndHttps()
		{
			ArchiveLocator http = ArchiveLocator.FromUri("http://example.com/archive.ap3");

			Assert.IsTrue(http.IsUri);
			Assert.IsNull(http.Path);
			Assert.AreEqual("http://example.com/archive.ap3", http.Uri.ToString());
			Assert.AreEqual("http://example.com/archive.ap3", http.ToString());

			ArchiveLocator https = ArchiveLocator.FromUri(new Uri("https://example.com/a.ap3"));

			Assert.IsTrue(https.IsUri);
			Assert.AreEqual(Uri.UriSchemeHttps, https.Uri.Scheme);
		}

		[Test]
		public void ArchiveLocator_FromUri_RejectsNonHttpSchemesAndRelativeUris()
		{
			Assert.Throws<ArgumentException>(() => ArchiveLocator.FromUri("ftp://example.com/a.ap3"));
			Assert.Throws<ArgumentException>(() => ArchiveLocator.FromUri("file:///tmp/a.ap3"));
			Assert.Throws<ArgumentException>(() => ArchiveLocator.FromUri("relative/path.ap3"));
			Assert.Throws<ArgumentException>(() => ArchiveLocator.FromUri((string)null));
			Assert.Throws<ArgumentNullException>(() => ArchiveLocator.FromUri((Uri)null));
		}

		[Test]
		public void ArchiveLocator_FileForm_Unchanged()
		{
			// The file form must behave exactly as before.
			ArchiveLocator viaCtor = new ArchiveLocator("/tmp/a.ap3");

			Assert.IsFalse(viaCtor.IsUri);
			Assert.IsNull(viaCtor.Uri);
			Assert.AreEqual("/tmp/a.ap3", viaCtor.Path);
			Assert.AreEqual("/tmp/a.ap3", viaCtor.ToString());

			ArchiveLocator viaFactory = ArchiveLocator.FromFile("/tmp/b.ap3");

			Assert.IsFalse(viaFactory.IsUri);
			Assert.AreEqual("/tmp/b.ap3", viaFactory.Path);

			Assert.Throws<ArgumentException>(() => ArchiveLocator.FromFile(null));
		}

		// ------------------------------------------------------------------
		// Download + cache
		// ------------------------------------------------------------------

		[Test]
		public void Open_UriLocator_DownloadsCachesAndMounts()
		{
			byte[] archiveBytes = BakeTestArchive();

			using (RemoteArchiveTestServer server = RemoteArchiveTestServer.TryStart(archiveBytes))
			{
				if (server == null)
				{
					Assert.Inconclusive("HttpListener unavailable on this host.");
					return;
				}

				string cacheDir = Path.Combine(_tempRoot, "cache");

				using (RemoteArchiveSource source = CreateSource(cacheDir))
				{
					using (IAssetArchive archive = source.Open(
						ArchiveLocator.FromUri(server.Url)))
					{
						Assert.AreEqual("test-archive", archive.Info.Name);
						Assert.AreEqual(2, archive.Manifest.Entries.Count);

						byte[] payload;

						Assert.IsTrue(archive.TryReadAllBytes("folder/asset-a.bin", out payload));

						CollectionAssert.AreEqual(
							ArchiveTestHelpers.DeterministicBytes(64 * 1024, 101),
							payload);
					}
				}

				// The download actually went over the wire.
				Assert.Greater(server.TotalGetCount, 0);

				// The cache copy and the persisted index exist.
				string cacheFile = GetSingleCacheFile(cacheDir);

				CollectionAssert.AreEqual(archiveBytes, File.ReadAllBytes(cacheFile));

				Assert.IsTrue(
					File.Exists(Path.Combine(cacheDir, RemoteArchiveCacheStore.IndexFileName)));
			}
		}

		[Test]
		public void CacheHit_SecondOpen_DoesNotRedownload()
		{
			byte[] archiveBytes = BakeTestArchive();

			using (RemoteArchiveTestServer server = RemoteArchiveTestServer.TryStart(archiveBytes))
			{
				if (server == null)
				{
					Assert.Inconclusive("HttpListener unavailable on this host.");
					return;
				}

				string cacheDir = Path.Combine(_tempRoot, "cache");

				// First mount populates the cache.
				using (RemoteArchiveSource source = CreateSource(cacheDir))
				using (IAssetArchive archive = source.Open(ArchiveLocator.FromUri(server.Url)))
				{
					Assert.AreEqual(2, archive.Manifest.Entries.Count);
				}

				Assert.Greater(server.TotalGetCount, 0);

				server.ResetCounters();

				// Second mount (a NEW source, exercising the persisted index)
				// must not touch the network at all.
				using (RemoteArchiveSource source = CreateSource(cacheDir))
				{
					using (IAssetArchive archive = source.Open(ArchiveLocator.FromUri(server.Url)))
					{
						byte[] payload;

						Assert.IsTrue(archive.TryReadAllBytes("asset-b.bin", out payload));

						CollectionAssert.AreEqual(
							ArchiveTestHelpers.DeterministicBytes(1000, 202),
							payload);
					}
				}

				Assert.AreEqual(0, server.TotalGetCount, "Cache hit re-downloaded the archive.");
				Assert.AreEqual(0, server.HeadRequestCount, "Cache hit re-probed the server.");
			}
		}

		[Test]
		public void CorruptCacheEntry_GarbageHeader_SameSize_IsRefetched()
		{
			byte[] archiveBytes = BakeTestArchive();

			using (RemoteArchiveTestServer server = RemoteArchiveTestServer.TryStart(archiveBytes))
			{
				if (server == null)
				{
					Assert.Inconclusive("HttpListener unavailable on this host.");
					return;
				}

				string cacheDir = Path.Combine(_tempRoot, "cache");

				using (RemoteArchiveSource source = CreateSource(cacheDir))
				using (IAssetArchive archive = source.Open(ArchiveLocator.FromUri(server.Url)))
				{
					Assert.AreEqual(2, archive.Manifest.Entries.Count);
				}

				// Corrupt the cached copy IN PLACE (same length, so the size
				// check passes; the archive layer's magic check must catch it).
				string cacheFile = GetSingleCacheFile(cacheDir);

				byte[] corrupted = File.ReadAllBytes(cacheFile);

				for (int i = 0; i < 64; i++)
					corrupted[i] ^= 0xFF;

				File.WriteAllBytes(cacheFile, corrupted);

				server.ResetCounters();

				using (RemoteArchiveSource source = CreateSource(cacheDir))
				{
					using (IAssetArchive archive = source.Open(ArchiveLocator.FromUri(server.Url)))
					{
						byte[] payload;

						Assert.IsTrue(archive.TryReadAllBytes("asset-b.bin", out payload));

						CollectionAssert.AreEqual(
							ArchiveTestHelpers.DeterministicBytes(1000, 202),
							payload);
					}
				}

				Assert.Greater(server.TotalGetCount, 0, "Corrupt cache entry was not refetched.");

				CollectionAssert.AreEqual(archiveBytes, File.ReadAllBytes(cacheFile));
			}
		}

		[Test]
		public void CorruptCacheEntry_TruncatedFile_IsRefetched()
		{
			byte[] archiveBytes = BakeTestArchive();

			using (RemoteArchiveTestServer server = RemoteArchiveTestServer.TryStart(archiveBytes))
			{
				if (server == null)
				{
					Assert.Inconclusive("HttpListener unavailable on this host.");
					return;
				}

				string cacheDir = Path.Combine(_tempRoot, "cache");

				using (RemoteArchiveSource source = CreateSource(cacheDir))
				using (IAssetArchive archive = source.Open(ArchiveLocator.FromUri(server.Url)))
				{
					Assert.AreEqual(2, archive.Manifest.Entries.Count);
				}

				string cacheFile = GetSingleCacheFile(cacheDir);

				// Truncate to half (size mismatch against the index).
				byte[] corrupted = File.ReadAllBytes(cacheFile);

				Array.Resize(ref corrupted, corrupted.Length / 2);

				File.WriteAllBytes(cacheFile, corrupted);

				server.ResetCounters();

				using (RemoteArchiveSource source = CreateSource(cacheDir))
				{
					using (IAssetArchive archive = source.Open(ArchiveLocator.FromUri(server.Url)))
					{
						Assert.AreEqual(2, archive.Manifest.Entries.Count);
					}
				}

				Assert.Greater(server.TotalGetCount, 0, "Truncated cache entry was not refetched.");

				CollectionAssert.AreEqual(archiveBytes, File.ReadAllBytes(cacheFile));
			}
		}

		[Test]
		public void CorruptCacheIndex_IsQuarantined_AndArchiveRefetched()
		{
			byte[] archiveBytes = BakeTestArchive();

			using (RemoteArchiveTestServer server = RemoteArchiveTestServer.TryStart(archiveBytes))
			{
				if (server == null)
				{
					Assert.Inconclusive("HttpListener unavailable on this host.");
					return;
				}

				string cacheDir = Path.Combine(_tempRoot, "cache");

				using (RemoteArchiveSource source = CreateSource(cacheDir))
				using (IAssetArchive archive = source.Open(ArchiveLocator.FromUri(server.Url)))
				{
					Assert.AreEqual(2, archive.Manifest.Entries.Count);
				}

				// Garbage index: quarantine + empty cache → refetch.
				File.WriteAllText(
					Path.Combine(cacheDir, RemoteArchiveCacheStore.IndexFileName),
					"{ not json !!!");

				server.ResetCounters();

				using (RemoteArchiveSource source = CreateSource(cacheDir))
				using (IAssetArchive archive = source.Open(ArchiveLocator.FromUri(server.Url)))
				{
					Assert.AreEqual(2, archive.Manifest.Entries.Count);
				}

				Assert.Greater(server.TotalGetCount, 0);

				// The fresh download rebuilt a valid index; the corrupt file was moved aside.
				Assert.IsTrue(
					Directory.GetFiles(cacheDir, "cache-index.json.corrupt-*").Length >= 1);
			}
		}

		// ------------------------------------------------------------------
		// Resume after restart
		// ------------------------------------------------------------------

		[Test]
		public void Resume_AfterClientRestart_ContinuesPartialDownload_ByteIdentical()
		{
			// 512 KiB payload → 64 chunks of 8 KiB.
			byte[] archiveBytes = BakeTestArchive(payloadASize: 512 * 1024);

			// Fixed port: the URL must survive the simulated restart.
			int port = GetFreePort();

			using (RemoteArchiveTestServer server = RemoteArchiveTestServer.TryStart(
				archiveBytes, port: port, perRangeDelayMs: 40))
			{
				if (server == null)
				{
					Assert.Inconclusive("HttpListener unavailable on this host.");
					return;
				}

				string cacheDir = Path.Combine(_tempRoot, "cache");

				string url = server.Url;

				// ---- session A: start, kill mid-download by disposing the client ----

				TransferClient clientA = CreateClient();

				RemoteArchiveSource sourceA = new RemoteArchiveSource(
					new RemoteArchiveSettings { CacheDirectory = cacheDir },
					clientA,
					ownsClient: false);

				IAsyncArchiveOpen handle = sourceA.OpenAsync(ArchiveLocator.FromUri(url));

				// Wait until several chunks have been served (partial download).
				// (RangedGetCount increments when the request is accepted; with a
				// 40 ms per-range delay, ≥ 12 served means ≥ 10 fully written and
				// checkpointed chunks — comfortably partial, comfortably resumed.)
				DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);

				while (server.RangedGetCount < 12)
				{
					if (DateTime.UtcNow > deadline)
						Assert.Fail("Download did not reach 12 served chunks in time.");

					Thread.Sleep(10);
				}

				// Kill: disposing the client aborts runners and flushes checkpoints.
				// The flush lands in the runner's finally, which can outlive the
				// client's 2 s shutdown wait — poll for the checkpoint file.
				clientA.Dispose();
				sourceA.Dispose();
				handle.Dispose();

				string cacheFile = RemoteArchiveCacheStore.ComputeLocalFileName(url);

				string cachePath = Path.Combine(cacheDir, cacheFile);

				deadline = DateTime.UtcNow + TimeSpan.FromSeconds(15);

				string[] checkpoints = new string[0];

				while (DateTime.UtcNow < deadline)
				{
					checkpoints = Directory.Exists(cacheDir)
						? Directory.GetFiles(cacheDir, "*.ftxmeta")
						: new string[0];

					if (checkpoints.Length >= 1)
						break;

					Thread.Sleep(50);
				}

				Assert.IsTrue(File.Exists(cachePath), "Partial cache file missing after kill.");

				Assert.IsTrue(checkpoints.Length >= 1, "No checkpoint survived the kill.");

				// Session-A bytes served so far (partial).
				long servedSessionA = server.BytesServedViaRanges;

				Assert.Greater(servedSessionA, 0);

				Assert.Less(servedSessionA, archiveBytes.Length, "Download finished before the kill — test is meaningless.");

				server.ResetCounters();

				// ---- session B: new client + source over the same cache dir ----

				using (TransferClient clientB = CreateClient())
				using (RemoteArchiveSource sourceB = new RemoteArchiveSource(
					new RemoteArchiveSettings { CacheDirectory = cacheDir },
					clientB,
					ownsClient: false))
				{
					using (IAssetArchive archive = sourceB.Open(ArchiveLocator.FromUri(url)))
					{
						byte[] payloadA;
						byte[] payloadB;

						Assert.IsTrue(archive.TryReadAllBytes("folder/asset-a.bin", out payloadA));
						Assert.IsTrue(archive.TryReadAllBytes("asset-b.bin", out payloadB));

						CollectionAssert.AreEqual(
							ArchiveTestHelpers.DeterministicBytes(512 * 1024, 101),
							payloadA);

						CollectionAssert.AreEqual(
							ArchiveTestHelpers.DeterministicBytes(1000, 202),
							payloadB);
					}
				}

				// Resume proof: session B re-served strictly fewer bytes than a
				// full download (the chunks already checkpointed by session A were
				// not re-fetched). One-chunk margin: even in the worst case session
				// A had several chunks checkpointed before the kill.
				Assert.Less(
					server.BytesServedViaRanges,
					archiveBytes.Length - 8192,
					"Session B re-downloaded (almost) the whole archive — resume did not engage. "
					+ "Served A: " + servedSessionA + ", served B: " + server.BytesServedViaRanges
					+ ", total: " + archiveBytes.Length);

				// The completed copy is byte-identical to the served archive.
				CollectionAssert.AreEqual(archiveBytes, File.ReadAllBytes(cachePath));
			}
		}

		// ------------------------------------------------------------------
		// Async handle: progress, failure, cancel
		// ------------------------------------------------------------------

		[Test]
		public void OpenAsync_ReportsProgress_AndCompletes()
		{
			byte[] archiveBytes = BakeTestArchive();

			using (RemoteArchiveTestServer server = RemoteArchiveTestServer.TryStart(archiveBytes))
			{
				if (server == null)
				{
					Assert.Inconclusive("HttpListener unavailable on this host.");
					return;
				}

				string cacheDir = Path.Combine(_tempRoot, "cache");

				using (RemoteArchiveSource source = CreateSource(cacheDir))
				using (IAsyncArchiveOpen handle = source.OpenAsync(ArchiveLocator.FromUri(server.Url)))
				{
					AwaitHandleTerminal(handle);

					Assert.IsTrue(handle.IsCompleted);
					Assert.IsFalse(handle.IsCanceled);
					Assert.IsNull(handle.Error);
					Assert.AreEqual(1f, handle.Progress);

					using (IAssetArchive archive = handle.Result())
					{
						Assert.AreEqual(2, archive.Manifest.Entries.Count);
					}

					// Result transfers exactly once.
					Assert.Throws<InvalidOperationException>(() => handle.Result());
				}
			}
		}

		[Test]
		public void OpenAsync_ServerMissing_FaultsHandle()
		{
			// Nothing listens on this port.
			string url = "http://localhost:" + GetFreePort() + "/archive.ap3";

			string cacheDir = Path.Combine(_tempRoot, "cache");

			using (RemoteArchiveSource source = CreateSource(cacheDir))
			using (IAsyncArchiveOpen handle = source.OpenAsync(ArchiveLocator.FromUri(url)))
			{
				AwaitHandleTerminal(handle);

				Assert.IsFalse(handle.IsCompleted);
				Assert.IsFalse(handle.IsCanceled);
				Assert.IsNotNull(handle.Error);
				Assert.AreEqual(1f, handle.Progress);

				Assert.Throws<InvalidOperationException>(() => handle.Result());

				// No cache entry was recorded for the failed open.
				Assert.IsFalse(
					File.Exists(Path.Combine(cacheDir, RemoteArchiveCacheStore.IndexFileName)));
			}
		}

		[Test]
		public void Cancel_StopsDownload_AndRecordsNoCacheEntry()
		{
			byte[] archiveBytes = BakeTestArchive(payloadASize: 512 * 1024);

			using (RemoteArchiveTestServer server = RemoteArchiveTestServer.TryStart(
				archiveBytes, perRangeDelayMs: 40))
			{
				if (server == null)
				{
					Assert.Inconclusive("HttpListener unavailable on this host.");
					return;
				}

				string cacheDir = Path.Combine(_tempRoot, "cache");

				using (RemoteArchiveSource source = CreateSource(cacheDir))
				{
					IAsyncArchiveOpen handle = source.OpenAsync(ArchiveLocator.FromUri(server.Url));

					// Wait for the download to actually start.
					DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);

					while (server.RangedGetCount < 2)
					{
						if (DateTime.UtcNow > deadline)
							Assert.Fail("Download did not start in time.");

						Thread.Sleep(10);
					}

					handle.Cancel();

					Assert.IsTrue(handle.IsCanceled);
					Assert.Throws<InvalidOperationException>(() => handle.Result());
				}

				// A cancelled open never records a completed cache entry.
				string indexPath = Path.Combine(cacheDir, RemoteArchiveCacheStore.IndexFileName);

				Assert.IsFalse(File.Exists(indexPath), "Cancelled open recorded a cache entry.");
			}
		}

		// ------------------------------------------------------------------
		// Locator discipline
		// ------------------------------------------------------------------

		[Test]
		public void Open_FileLocator_IsRejected()
		{
			string cacheDir = Path.Combine(_tempRoot, "cache");

			using (RemoteArchiveSource source = CreateSource(cacheDir))
			{
				Assert.Throws<ArgumentException>(
					() => source.Open(ArchiveLocator.FromFile("/tmp/nope.ap3")));

				Assert.Throws<ArgumentException>(
					() => source.OpenAsync(ArchiveLocator.FromFile("/tmp/nope.ap3")));
			}
		}

		// ------------------------------------------------------------------
		// Helpers
		// ------------------------------------------------------------------

		/// <summary>
		/// Bakes the standard two-entry test archive (entry A: deterministic
		/// payload of <paramref name="payloadASize"/> bytes; entry B: 1000 bytes).
		/// </summary>
		private static byte[] BakeTestArchive(int payloadASize = 64 * 1024)
		{
			Guid guidA = ArchiveTestHelpers.DeterministicGuid(1001);
			Guid guidB = ArchiveTestHelpers.DeterministicGuid(1002);

			return ArchiveTestHelpers.BakeToBytes(writer =>
			{
				writer.AddEntry(
					guidA, "asset-a", "RawBytes", "VFSLink", "folder/asset-a.bin",
					ArchiveTestHelpers.DeterministicBytes(payloadASize, 101));

				writer.AddEntry(
					guidB, "asset-b", "RawBytes", "VFSLink", "asset-b.bin",
					ArchiveTestHelpers.DeterministicBytes(1000, 202));
			});
		}

		/// <summary>Small-chunk client settings (checkpointing on, fast intervals).</summary>
		private static FileTransferSettings CreateSettings()
		{
			return new FileTransferSettings
			{
				ChunkSizeBytes = 8192,
				MaxChannels = 2,
				IoBufferSize = 4096,
				MaxChunkRetries = 3,
				MaxRetryDelayMs = 100,
				ConnectTimeoutMs = 5000,
				CheckpointMinIntervalMs = 0
			};
		}

		private static TransferClient CreateClient()
		{
			return new TransferClient(CreateSettings());
		}

		private static RemoteArchiveSource CreateSource(string cacheDir)
		{
			return new RemoteArchiveSource(
				new RemoteArchiveSettings { CacheDirectory = cacheDir },
				CreateClient(),
				ownsClient: true);
		}

		private static string GetSingleCacheFile(string cacheDir)
		{
			string[] files = Directory.GetFiles(
				cacheDir, "*" + RemoteArchiveCacheStore.ArchiveFileExtension);

			Assert.AreEqual(1, files.Length, "Expected exactly one cached archive file.");

			return files[0];
		}

		private static void AwaitHandleTerminal(IAsyncArchiveOpen handle)
		{
			DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);

			while (!handle.IsCompleted && !handle.IsCanceled && handle.Error == null)
			{
				if (DateTime.UtcNow > deadline)
					Assert.Fail("The remote archive open did not reach a terminal state in time.");

				Thread.Sleep(10);
			}
		}

		private static int GetFreePort()
		{
			var listener = new System.Net.Sockets.TcpListener(
				System.Net.IPAddress.Loopback, 0);

			listener.Start();

			int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;

			listener.Stop();

			return port;
		}
	}
}
