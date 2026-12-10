using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	/// <summary>
	/// S3 tests: probe decision tree + streaming fetch of the real
	/// <see cref="HttpProtocolHandler"/> against the loopback server, and the
	/// retry/fatal classification + backoff policy (spec §8, §4.5).
	/// </summary>
	[TestFixture]
	public class HttpProtocolHandlerTests
	{
		private FileTransferSettings settings;

		[SetUp]
		public void SetUp()
		{
			settings = TransferTestHelpers.CreateSettings();
		}

		// ------------------------------------------------------------
		// Probe decision tree (loopback)
		// ------------------------------------------------------------

		[Test]
		public async Task Probe_KnownSizeServer_ReturnsKnownSizeWithTotal()
		{
			using (LoopbackServer server = LoopbackServer.TryStart(
				LoopbackServer.EBehavior.KnownSize, 96 * 1024))
			{
				if (server == null)
					Assert.Inconclusive("HttpListener unavailable on this host.");

				using (var handler = new HttpProtocolHandler(settings))
				{
					ProbeResult probe = await handler.ProbeAsync(
						new Uri(server.Url), settings.ChunkSizeBytes, default);

					Assert.AreEqual(EAcquisitionMode.KnownSize, probe.Mode);

					Assert.AreEqual(server.Payload.Length, probe.TotalBytes);
				}
			}
		}

		[Test]
		public async Task Probe_RangeDiscoveryServer_ReturnsRangeDiscoveryUnknownTotal()
		{
			using (LoopbackServer server = LoopbackServer.TryStart(
				LoopbackServer.EBehavior.RangeDiscoveryNoLength, 96 * 1024))
			{
				if (server == null)
					Assert.Inconclusive("HttpListener unavailable on this host.");

				using (var handler = new HttpProtocolHandler(settings))
				{
					ProbeResult probe = await handler.ProbeAsync(
						new Uri(server.Url), settings.ChunkSizeBytes, default);

					Assert.AreEqual(EAcquisitionMode.RangeDiscovery, probe.Mode);

					Assert.AreEqual(-1, probe.TotalBytes);
				}
			}
		}

		[Test]
		public async Task Probe_Chunked200Server_ReturnsStream()
		{
			using (LoopbackServer server = LoopbackServer.TryStart(
				LoopbackServer.EBehavior.Chunked200NoLength, 96 * 1024))
			{
				if (server == null)
					Assert.Inconclusive("HttpListener unavailable on this host.");

				using (var handler = new HttpProtocolHandler(settings))
				{
					ProbeResult probe = await handler.ProbeAsync(
						new Uri(server.Url), settings.ChunkSizeBytes, default);

					Assert.AreEqual(EAcquisitionMode.Stream, probe.Mode);
				}
			}
		}

		[Test]
		public async Task Probe_Redirect_SurfacesResolvedUrl()
		{
			using (LoopbackServer server = LoopbackServer.TryStart(
				LoopbackServer.EBehavior.KnownSize, 32 * 1024))
			{
				if (server == null)
					Assert.Inconclusive("HttpListener unavailable on this host.");

				using (var handler = new HttpProtocolHandler(settings))
				{
					ProbeResult probe = await handler.ProbeAsync(
						new Uri(server.RedirectUrl), settings.ChunkSizeBytes, default);

					Assert.AreEqual(server.Url, probe.ResolvedUrl);

					Assert.AreEqual(server.Payload.Length, probe.TotalBytes);
				}
			}
		}

		// ------------------------------------------------------------
		// Probe decision tree (fake, incl. fatal + ETag capture)
		// ------------------------------------------------------------

		[Test]
		public async Task Probe_Fake_KnownSize_CapturesETagAndLastModified()
		{
			var fake = new FakeProtocolHandler(
				TempScope.Pattern(12345),
				FakeProtocolHandler.EBehavior.KnownSize);

			ProbeResult probe = await fake.ProbeAsync(
				new Uri(TransferTestHelpers.FakeUrl), 4096, default);

			Assert.AreEqual(EAcquisitionMode.KnownSize, probe.Mode);

			Assert.AreEqual(12345, probe.TotalBytes);

			Assert.AreEqual(fake.ProbeETag, probe.ETag);

			Assert.AreEqual(fake.ProbeLastModified, probe.LastModified);
		}

		[Test]
		public async Task Probe_FatalStatus_Throws()
		{
			var fake = new FakeProtocolHandler(
				TempScope.Pattern(100),
				FakeProtocolHandler.EBehavior.KnownSize)
			{
				FailProbeOnOrdinal = 0
			};

			// AssertThrowsAsync over ThrowsAsync: the latter blocks the calling
			// thread and wedges the Unity EditMode async-test pump.
			await TransferTestHelpers.AssertThrowsAsync<HttpStatusException>(
				async () => await fake.ProbeAsync(
					new Uri(TransferTestHelpers.FakeUrl), 4096, default));
		}

		// ------------------------------------------------------------
		// Streaming fetch (loopback): exact bytes at exact offsets
		// ------------------------------------------------------------

		[Test]
		public async Task FetchRange_StreamsExactBytesAtExactOffsets()
		{
			using (LoopbackServer server = LoopbackServer.TryStart(
				LoopbackServer.EBehavior.KnownSize, 100_000))
			{
				if (server == null)
					Assert.Inconclusive("HttpListener unavailable on this host.");

				var sink = new RecordingSink(100_000);

				using (var handler = new HttpProtocolHandler(settings))
				{
					RangeFetchResult result = await handler.FetchRangeAsync(
						new Uri(server.Url),
						1000,
						50_999,
						sink,
						null,
						default);

					Assert.AreEqual(ERangeFetchOutcome.Ok, result.Outcome);

					Assert.AreEqual(50_999, result.FinalEnd);

					Assert.AreEqual(50_000, result.BytesWritten);
				}

				// FetchRangeAsync writes chunk bodies at ABSOLUTE file offsets
				// into the sink (the pipeline hands it the storage directly,
				// so the whole file assembles in place). The RecordingSink is
				// zero-initialized and this test fetched only [1000, 50999],
				// so a full-buffer comparison against Pattern(100_000) can
				// never pass: content[0] is never written by ANY correct fetch
				// of that range (it stays 0 while Pattern(100_000)[0] is 17).
				// "Exact bytes at exact offsets" is encoded by comparing the
				// fetched slice at its absolute position.
				var expectedSlice = new byte[50_000];

				Array.Copy(server.Payload, 1000, expectedSlice, 0, 50_000);

				var actualSlice = new byte[50_000];

				Array.Copy(sink.Content, 1000, actualSlice, 0, 50_000);

				TempScope.AssertBytesEqual(
					expectedSlice,
					actualSlice,
					"sink content");

				// Bytes outside the fetched range were never touched (the
				// exact-offset guarantee works in both directions).
				Assert.AreEqual(0, sink.Content[0], "byte before the range must stay untouched");

				Assert.AreEqual(0, sink.Content[51_000], "byte after the range must stay untouched");

				// Streaming granularity: the 50 KB range arrived in more than
				// one buffer write (never whole-chunk buffered).
				Assert.Greater(
					sink.WriteCount,
					1,
					"expected multiple pooled buffer writes");
			}
		}

		[Test]
		public async Task FetchRange_PastEof_ReturnsRangeNotSatisfiable()
		{
			using (LoopbackServer server = LoopbackServer.TryStart(
				LoopbackServer.EBehavior.KnownSize, 4096))
			{
				if (server == null)
					Assert.Inconclusive("HttpListener unavailable on this host.");

				var sink = new RecordingSink(0);

				using (var handler = new HttpProtocolHandler(settings))
				{
					RangeFetchResult result = await handler.FetchRangeAsync(
						new Uri(server.Url),
						4096,
						8191,
						sink,
						null,
						default);

					Assert.AreEqual(ERangeFetchOutcome.RangeNotSatisfiable, result.Outcome);

					Assert.AreEqual(0, sink.WriteCount);
				}
			}
		}

		[Test]
		public async Task FetchRange_ShortRead_ReturnsFinalEnd()
		{
			using (LoopbackServer server = LoopbackServer.TryStart(
				LoopbackServer.EBehavior.RangeDiscoveryNoLength, 5000))
			{
				if (server == null)
					Assert.Inconclusive("HttpListener unavailable on this host.");

				var sink = new RecordingSink(5000);

				using (var handler = new HttpProtocolHandler(settings))
				{
					// Ask beyond EOF: the server clamps and short-reads.
					RangeFetchResult result = await handler.FetchRangeAsync(
						new Uri(server.Url),
						4000,
						7999,
						sink,
						null,
						default);

					Assert.AreEqual(ERangeFetchOutcome.ShortRead, result.Outcome);

					Assert.AreEqual(4999, result.FinalEnd);

					Assert.AreEqual(1000, result.BytesWritten);
				}
			}
		}

		[Test]
		public async Task FetchRange_FullContentInsteadOfRange_BodyNotConsumed()
		{
			using (LoopbackServer server = LoopbackServer.TryStart(
				LoopbackServer.EBehavior.Chunked200NoLength, 4096))
			{
				if (server == null)
					Assert.Inconclusive("HttpListener unavailable on this host.");

				var sink = new RecordingSink(0);

				using (var handler = new HttpProtocolHandler(settings))
				{
					RangeFetchResult result = await handler.FetchRangeAsync(
						new Uri(server.Url),
						0,
						4095,
						sink,
						null,
						default);

					Assert.AreEqual(
						ERangeFetchOutcome.FullContentInsteadOfRange,
						result.Outcome);

					// The escalation contract: the body is NOT consumed.
					Assert.AreEqual(0, result.BytesWritten);

					Assert.AreEqual(0, sink.WriteCount);
				}
			}
		}

		[Test]
		public async Task CopyBody_WritesWholePayloadSequentially()
		{
			using (LoopbackServer server = LoopbackServer.TryStart(
				LoopbackServer.EBehavior.Chunked200NoLength, 70_000))
			{
				if (server == null)
					Assert.Inconclusive("HttpListener unavailable on this host.");

				var destination = new System.IO.MemoryStream();

				long progressReports = 0;

				var progress = new Progress<long>(n => Interlocked.Add(ref progressReports, n));

				using (var handler = new HttpProtocolHandler(settings))
				{
					long total = await handler.CopyBodyAsync(
						new Uri(server.Url),
						destination,
						progress,
						default);

					Assert.AreEqual(server.Payload.Length, total);
				}

				TempScope.AssertBytesEqual(
					server.Payload,
					destination.ToArray(),
					"copy body");

				Assert.AreEqual(server.Payload.Length, progressReports);
			}
		}

		// ------------------------------------------------------------
		// §8 classification + §4.5 backoff policy (pure)
		// ------------------------------------------------------------

		[Test]
		public void Classifier_RetryableStatuses_AreRetryable()
		{
			int[] retryable = { 408, 429, 500, 502, 503, 504 };

			foreach (int status in retryable)
			{
				Assert.IsTrue(
					TransferErrorClassifier.IsRetryable(
						new HttpStatusException(status, "reason", "http://x")),
					$"status {status} should be retryable");
			}
		}

		[Test]
		public void Classifier_FatalStatuses_AreNotRetryable()
		{
			int[] fatal = { 400, 401, 403, 404, 410, 416 };

			foreach (int status in fatal)
			{
				Assert.IsFalse(
					TransferErrorClassifier.IsRetryable(
						new HttpStatusException(status, "reason", "http://x")),
					$"status {status} should be fatal");
			}
		}

		[Test]
		public void Classifier_SocketReset_IsRetryable()
		{
			Assert.IsTrue(
				TransferErrorClassifier.IsRetryable(
					new System.Net.Sockets.SocketException(
						(int)System.Net.Sockets.SocketError.ConnectionReset)));

			Assert.IsTrue(
				TransferErrorClassifier.IsRetryable(new TimeoutException()));
		}

		[Test]
		public void Classifier_UnknownFailures_AreFatal()
		{
			Assert.IsFalse(
				TransferErrorClassifier.IsRetryable(new InvalidOperationException()));

			Assert.IsFalse(
				TransferErrorClassifier.IsRetryable(new HttpRequestException("DNS failure")));

			// Cancellation is never classified.
			Assert.IsFalse(
				TransferErrorClassifier.IsRetryable(new OperationCanceledException()));
		}

		[Test]
		public void Backoff_IsExponentialWithJitter_AndCapped()
		{
			var random = new Random(1);

			// Attempt n: 2^n s + [0, 1) s.
			for (int attempt = 1; attempt <= 3; attempt++)
			{
				for (int i = 0; i < 20; i++)
				{
					TimeSpan delay = TransferErrorClassifier.ComputeBackoff(
						attempt, 30_000, random);

					double expectedBase = Math.Pow(2, attempt) * 1000;

					Assert.GreaterOrEqual(delay.TotalMilliseconds, expectedBase);

					Assert.Less(
						delay.TotalMilliseconds,
						expectedBase + TransferErrorClassifier.JitterMaxMs);
				}
			}

			// Cap: attempt 10 would be 1024 s — capped at MaxRetryDelay.
			TimeSpan capped = TransferErrorClassifier.ComputeBackoff(10, 30_000, random);

			Assert.AreEqual(30_000, capped.TotalMilliseconds);
		}

		// ------------------------------------------------------------
		// Recording sink for fetch streaming assertions
		// ------------------------------------------------------------

		private sealed class RecordingSink : IPositionalSink
		{
			public RecordingSink(int capacity)
			{
				Content = new byte[capacity];
			}

			public byte[] Content { get; }

			public int WriteCount { get; private set; }

			public Task WriteAsync(long offset, byte[] buffer, int count, CancellationToken ct)
			{
				Array.Copy(buffer, 0, Content, offset, count);

				WriteCount++;

				return Task.CompletedTask;
			}
		}
	}
}
