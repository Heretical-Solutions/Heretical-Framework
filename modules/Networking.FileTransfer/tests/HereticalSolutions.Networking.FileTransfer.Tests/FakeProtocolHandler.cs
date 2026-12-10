using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	/// <summary>
	/// In-memory <see cref="IProtocolHandler"/> double with a scriptable
	/// per-request behavior set (test plan §1.1). Every request is appended to
	/// <see cref="Log"/> (in arrival order) so tests can prove "no re-fetch of
	/// written chunks" and the discovery overshoot bound.
	/// </summary>
	public sealed class FakeProtocolHandler : IProtocolHandler
	{
		public enum EBehavior
		{
			/// <summary>206 with "/total" in Content-Range (KnownSize).</summary>
			KnownSize,

			/// <summary>206 without total, 416 past EOF (RangeDiscovery).</summary>
			RangeDiscovery,

			/// <summary>200 always, no range support (Stream).</summary>
			Stream,

			/// <summary>
			/// 206 at the probe, 200 to every ranged GET afterwards — drives
			/// the mid-download 200 switch.
			/// </summary>
			MidSwitch
		}

		public enum ERequestKind
		{
			ProbeHead,
			ProbeGet,
			Fetch,
			Body
		}

		public readonly struct LogEntry
		{
			public LogEntry(ERequestKind kind, long start, long end)
			{
				Kind = kind;
				Start = start;
				End = end;
			}

			public ERequestKind Kind { get; }

			/// <summary>Fetch only: requested start (-1 otherwise).</summary>
			public long Start { get; }

			/// <summary>Fetch only: requested end (-1 otherwise).</summary>
			public long End { get; }
		}

		private readonly object sync = new object();

		private readonly List<LogEntry> log = new List<LogEntry>();

		private byte[] payload;

		private int fetchCount;

		public FakeProtocolHandler(byte[] payload, EBehavior behavior)
		{
			this.payload = payload ?? Array.Empty<byte>();

			Behavior = behavior;
		}

		public EBehavior Behavior { get; }

		/// <summary>Replaces the payload (used to grow a truncated destination in tests).</summary>
		public byte[] Payload
		{
			get { return payload; }
			set { payload = value ?? Array.Empty<byte>(); }
		}

		/// <summary>Artificial per-request latency (fetch + body copy).</summary>
		public int LatencyMs { get; set; }

		/// <summary>
		/// One-shot pause gate for "pause mid-download" tests. When ≥ 0, once
		/// <see cref="PauseGateThresholdBytes"/> bytes have been written to
		/// sinks, every subsequent <see cref="FetchRangeAsync"/> blocks until
		/// <see cref="ReleasePauseGate"/> is called (or its cancellation token
		/// fires — an aborting pause/cancel still interrupts the wait per D4).
		/// This makes the pause deterministic: the job cannot complete before
		/// the test issues PauseAsync, no matter how the host schedules async
		/// continuations (free-running thread pool in the standalone runner vs
		/// the frame-pumped Unity EditMode synchronization context, where a
		/// small payload can otherwise finish before the pause is even issued).
		/// Release is permanent (one-shot); re-arm by setting the threshold
		/// again. Dispose releases the gate as a hang-safe fallback.
		/// </summary>
		public long PauseGateThresholdBytes
		{
			get { return pauseGateThresholdBytes; }
			set
			{
				lock (gateSync)
				{
					pauseGateThresholdBytes = value;

					if (value >= 0)
					{
						// (Re-)arm: release any waiter on the previous gate,
						// then install a fresh closed one.
						gateOpen.TrySetResult(null);

						pauseGateReleased = false;

						gateOpen = new TaskCompletionSource<object>(
							TaskCreationOptions.RunContinuationsAsynchronously);
					}
					else
					{
						// Disarm: open the gate so any waiter unblocks.
						pauseGateReleased = true;

						gateOpen.TrySetResult(null);
					}
				}
			}
		}

		/// <summary>
		/// Total payload bytes written to sinks so far. This is the pause
		/// gate's own signal, so waiting on it (rather than the client
		/// snapshot, whose publication can lag the gate under the Unity
		/// EditMode frame pump) is race-free by construction.
		/// </summary>
		public long BytesWritten
		{
			get { return Interlocked.Read(ref bytesWrittenToSinks); }
		}

		private readonly object gateSync = new object();

		private long pauseGateThresholdBytes = -1;

		private long bytesWrittenToSinks;

		private bool pauseGateReleased;

		private TaskCompletionSource<object> gateOpen =
			new TaskCompletionSource<object>(
				TaskCreationOptions.RunContinuationsAsynchronously);

		/// <summary>Opens the pause gate permanently (see <see cref="PauseGateThresholdBytes"/>).</summary>
		public void ReleasePauseGate()
		{
			lock (gateSync)
			{
				pauseGateReleased = true;

				gateOpen.TrySetResult(null);
			}
		}

		/// <summary>
		/// Blocks while the gate is engaged (threshold reached, not released);
		/// returns immediately otherwise. Honors the fetch cancellation token.
		/// </summary>
		private async Task WaitForPauseGateAsync(CancellationToken ct)
		{
			Task wait = null;

			lock (gateSync)
			{
				if (pauseGateThresholdBytes >= 0
					&& !pauseGateReleased
					&& Interlocked.Read(ref bytesWrittenToSinks) >= pauseGateThresholdBytes)
				{
					wait = gateOpen.Task;
				}
			}

			if (wait == null)
				return;

			// No Task.WaitAsync on netstandard2.1 — race the gate against a
			// token-driven delay, then let the throw below surface the abort.
			await Task.WhenAny(
				wait,
				Task.Delay(Timeout.Infinite, ct)).ConfigureAwait(false);

			ct.ThrowIfCancellationRequested();
		}

		/// <summary>IoBufferSize-equivalent slice size for sink writes.</summary>
		public int SliceSize { get; set; } = 8192;

		/// <summary>
		/// Throw this on the Nth fetch of ranges starting at these offsets
		/// (0-based N; retryable exceptions drive the §8 retry path).
		/// </summary>
		public List<KeyValuePair<int, Exception>> FaultOnFetches { get; } =
			new List<KeyValuePair<int, Exception>>();

		/// <summary>When ≥ 0, the fetch with this ordinal answers 200 (escalation).</summary>
		public int FullContentOnFetch { get; set; } = -1;

		/// <summary>When ≥ 0, the probe with this ordinal answers 404 (fatal).</summary>
		public int FailProbeOnOrdinal { get; set; } = -1;

		/// <summary>
		/// Optional URL prefix this fake claims. Null (the default) claims every
		/// http/https/fake URI — fine for single-handler clients. Set it when
		/// several fakes share one client so each job resolves to its own fake
		/// instead of every job landing on the first registered one.
		/// </summary>
		public string UrlClaimPrefix { get; set; }

		private int probeCount;

		/// <summary>ETag surfaced by the probe (R2 capture tests).</summary>
		public string ProbeETag { get; set; } = "\"fake-etag\"";

		/// <summary>Last-Modified surfaced by the probe (R2 capture tests).</summary>
		public DateTimeOffset ProbeLastModified { get; set; } =
			new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

		/// <summary>Every request, in arrival order.</summary>
		public IReadOnlyList<LogEntry> Log
		{
			get
			{
				lock (sync)
				{
					return log.ToArray();
				}
			}
		}

		/// <summary>Fetch requests (Start, End), in arrival order.</summary>
		public List<(long Start, long End)> FetchLog()
		{
			var result = new List<(long, long)>();

			lock (sync)
			{
				foreach (LogEntry entry in log)
				{
					if (entry.Kind == ERequestKind.Fetch)
						result.Add((entry.Start, entry.End));
				}
			}

			return result;
		}

		public bool CanHandle(Uri uri)
		{
			if (uri == null)
				return false;

			bool schemeMatches =
				uri.Scheme == Uri.UriSchemeHttp
				|| uri.Scheme == Uri.UriSchemeHttps
				|| uri.Scheme == "fake";

			if (!schemeMatches)
				return false;

			return UrlClaimPrefix == null
				|| uri.OriginalString.StartsWith(
					UrlClaimPrefix,
					StringComparison.Ordinal);
		}

		public Task<ProbeResult> ProbeAsync(Uri uri, long probeLength, CancellationToken ct)
		{
			int ordinal;

			lock (sync)
			{
				log.Add(new LogEntry(ERequestKind.ProbeHead, -1, -1));

				ordinal = probeCount++;
			}

			ct.ThrowIfCancellationRequested();

			if (ordinal == FailProbeOnOrdinal)
				throw new HttpStatusException(404, "Not Found", uri.ToString());

			switch (Behavior)
			{
				case EBehavior.KnownSize:
				case EBehavior.MidSwitch:
					return Task.FromResult(new ProbeResult(
						EAcquisitionMode.KnownSize,
						payload.Length,
						uri.ToString(),
						ProbeETag,
						ProbeLastModified));

				case EBehavior.RangeDiscovery:
					return Task.FromResult(new ProbeResult(
						EAcquisitionMode.RangeDiscovery,
						-1,
						uri.ToString(),
						ProbeETag,
						ProbeLastModified));

				default:
					return Task.FromResult(new ProbeResult(
						EAcquisitionMode.Stream,
						payload.Length, // 200 carries the length for progress
						uri.ToString(),
						ProbeETag,
						ProbeLastModified));
			}
		}

		public async Task<RangeFetchResult> FetchRangeAsync(
			Uri uri,
			long startInclusive,
			long endInclusive,
			IPositionalSink sink,
			IProgress<long> chunkBytes,
			CancellationToken ct)
		{
			int ordinal;

			lock (sync)
			{
				log.Add(new LogEntry(ERequestKind.Fetch, startInclusive, endInclusive));

				ordinal = fetchCount++;
			}

			foreach (KeyValuePair<int, Exception> fault in FaultOnFetches)
			{
				if (fault.Key == ordinal)
					throw fault.Value;
			}

			// Latency must honor the token with bounded granularity: real HTTP
			// I/O aborts promptly on cancellation, so an aborting pause/cancel
			// must not wait out the whole artificial latency.
			await DelayCancellable(LatencyMs, ct).ConfigureAwait(false);

			ct.ThrowIfCancellationRequested();

			// Deterministic pause point for pause-mid-download tests: once the
			// armed threshold is reached, further fetches park here until the
			// test releases the gate (or the pause/cancel aborts the wait).
			await WaitForPauseGateAsync(ct).ConfigureAwait(false);

			if (ordinal == FullContentOnFetch || Behavior == EBehavior.MidSwitch)
				return RangeFetchResult.FullContentInsteadOfRange();

			if (Behavior == EBehavior.Stream)
				return RangeFetchResult.FullContentInsteadOfRange();

			if (startInclusive >= payload.Length)
				return RangeFetchResult.RangeNotSatisfiable();

			long effectiveEnd = Math.Min(endInclusive, payload.Length - 1);

			long count = effectiveEnd - startInclusive + 1;

			long offset = startInclusive;

			long remaining = count;

			while (remaining > 0)
			{
				int slice = (int)Math.Min(SliceSize, remaining);

				await sink
					.WriteAsync(offset, SliceOf(offset, slice), slice, ct)
					.ConfigureAwait(false);

				Interlocked.Add(ref bytesWrittenToSinks, slice);

				offset += slice;

				remaining -= slice;

				chunkBytes?.Report(slice);
			}

			if (count < endInclusive - startInclusive + 1)
				return RangeFetchResult.ShortRead(effectiveEnd, count);

			return RangeFetchResult.Ok(endInclusive, count);
		}

		public async Task<long> CopyBodyAsync(
			Uri uri,
			Stream destination,
			IProgress<long> bytesWritten,
			CancellationToken ct)
		{
			lock (sync)
			{
				log.Add(new LogEntry(ERequestKind.Body, -1, -1));
			}

			long total = 0;

			int offset = 0;

			while (offset < payload.Length)
			{
				ct.ThrowIfCancellationRequested();

				await DelayCancellable(LatencyMs, ct).ConfigureAwait(false);

				int slice = Math.Min(SliceSize, payload.Length - offset);

				await destination
					.WriteAsync(payload, offset, slice, ct)
					.ConfigureAwait(false);

				offset += slice;

				total += slice;

				bytesWritten?.Report(slice);
			}

			await destination.FlushAsync(ct).ConfigureAwait(false);

			return total;
		}

		public void Dispose()
		{
			// Hang-safe fallback: never leave a gated fetch parked forever.
			ReleasePauseGate();
		}

		private static async Task DelayCancellable(int milliseconds, CancellationToken ct)
		{
			while (milliseconds > 0)
			{
				int slice = Math.Min(milliseconds, 2);

				await Task.Delay(slice, ct).ConfigureAwait(false);

				milliseconds -= slice;
			}
		}

		private byte[] SliceOf(long offset, int count)
		{
			var slice = new byte[count];

			Array.Copy(payload, offset, slice, 0, count);

			return slice;
		}
	}
}
