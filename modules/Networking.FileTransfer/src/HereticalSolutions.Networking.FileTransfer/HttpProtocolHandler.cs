using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// HTTP/HTTPS <see cref="IProtocolHandler"/> (spec §4.3).
	///
	/// Probe semantics (KnownSize / RangeDiscovery / Stream decision tree, incl.
	/// 200/206/416 handling and redirect-resolved URLs) are ported from the
	/// legacy module's HttpProtocolHandler, whose probe behavior was correct
	/// ("ported, not reinvented"). The fetch path is new: bytes stream through
	/// pooled buffers into an <see cref="IPositionalSink"/> — no whole-chunk
	/// <c>byte[]</c>, no <c>ReadAsByteArrayAsync</c> (spec §9).
	///
	/// Notable differences from the legacy handler:
	///  - <see cref="HttpClientHandler.AutomaticDecompression"/> is OFF for every
	///    request and ranged requests send <c>Accept-Encoding: identity</c>: a
	///    gzip-encoded 206 would break offset math (fixes a latent corruption
	///    bug in the legacy handler, which enabled decompression globally).
	///  - No global body timeout (<see cref="System.Net.Http.HttpClient.Timeout"/>
	///    stays infinite; connect timeout is applied via a linked CTS around
	///    header acquisition only, per spec §6 ConnectTimeoutMs).
	///  - Non-2xx/206/416 statuses surface as <see cref="HttpStatusException"/>
	///    so the scheduler can classify retryable vs fatal (spec §8).
	///
	/// Extra request headers (e.g. Authorization) are fixed per handler instance;
	/// the client creates one instance per job when a request carries headers.
	/// </summary>
	public sealed class HttpProtocolHandler : IProtocolHandler
	{
		private readonly HttpClient httpClient;

		private readonly FileTransferSettings settings;

		private readonly BufferPool bufferPool;

		private readonly IReadOnlyDictionary<string, string> extraHeaders;

		private readonly ILogger logger;

		/// <summary>Creates the handler over the module-wide default settings.</summary>
		public HttpProtocolHandler(
			FileTransferSettings settings,
			BufferPool bufferPool = null,
			ILogger logger = null)
			: this(settings, bufferPool, null, logger)
		{
		}

		/// <summary>
		/// Creates the handler. <paramref name="extraHeaders"/> (e.g. Authorization
		/// from <see cref="TransferRequest.Headers"/>) are added to every request;
		/// invalid header names/values are skipped with a warning rather than
		/// throwing at composition time.
		/// </summary>
		public HttpProtocolHandler(
			FileTransferSettings settings,
			BufferPool bufferPool,
			IReadOnlyDictionary<string, string> extraHeaders,
			ILogger logger = null)
		{
			this.settings = settings
				?? throw new ArgumentNullException(nameof(settings));

			this.bufferPool = bufferPool ?? new BufferPool();

			this.extraHeaders = extraHeaders;

			this.logger = logger;

			var handler = new HttpClientHandler
			{
				// Decompression stays OFF: ranged requests must receive raw bytes
				// (spec S3 notes — a gzip-encoded 206 breaks offset math).
				AutomaticDecompression = DecompressionMethods.None,

				AllowAutoRedirect = true,
				MaxAutomaticRedirections = 10
			};

			httpClient = new HttpClient(handler)
			{
				// No global Timeout — large downloads exceed any fixed budget.
				// Cancellation comes from the caller's token; connect timeout is
				// applied via a linked CTS around header acquisition.
				Timeout = System.Threading.Timeout.InfiniteTimeSpan
			};

			httpClient.DefaultRequestHeaders.Connection.Add("keep-alive");

			// Browser-like headers so WAF/CDN setups don't reject the client for
			// looking like a bot (ported from the legacy handler).
			if (!string.IsNullOrEmpty(settings.UserAgent))
			{
				httpClient.DefaultRequestHeaders.TryAddWithoutValidation(
					"User-Agent", settings.UserAgent);
			}

			httpClient.DefaultRequestHeaders.TryAddWithoutValidation(
				"Accept", "*/*");
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation(
				"Accept-Language", "en-US,en;q=0.9");
		}

		/// <inheritdoc/>
		public bool CanHandle(Uri uri)
		{
			return uri != null
				&& (uri.Scheme == Uri.UriSchemeHttp
					|| uri.Scheme == Uri.UriSchemeHttps);
		}

		/// <inheritdoc/>
		public async Task<ProbeResult> ProbeAsync(
			Uri uri,
			long probeLength,
			CancellationToken ct)
		{
			if (uri == null)
				throw new ArgumentNullException(nameof(uri));

			// 1. HEAD (best effort) — may give Content-Length directly.
			try
			{
				using (var request = CreateRequest(HttpMethod.Head, uri, ranged: false))
				using (var response = await SendWithConnectTimeout(
					request, ct).ConfigureAwait(false))
				{
					string resolvedUrl = GetResolvedUrl(response, uri);

					if (response.IsSuccessStatusCode
						&& response.Content.Headers.ContentLength.HasValue
						&& response.Content.Headers.ContentLength.Value > 0)
					{
						return new ProbeResult(
							EAcquisitionMode.KnownSize,
							response.Content.Headers.ContentLength.Value,
							resolvedUrl,
							GetETag(response),
							GetLastModified(response));
					}
				}
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (Exception exception)
			{
				// HEAD may not be supported (405) or may fail on exotic servers.
				// Fall through to the ranged probe (ported legacy behavior).
				logger?.Log(
					$"[FileTransferV2] HEAD probe for {uri} failed " +
					$"({exception.GetType().Name}: {exception.Message}); " +
					"falling back to the ranged probe.");
			}

			// 2. Ranged GET probe: Range: bytes=0-(N-1). The status decides the mode.
			using (var request = CreateRequest(HttpMethod.Get, uri, ranged: true))
			{
				long probeEnd = probeLength > 0 ? probeLength - 1 : 0;

				request.Headers.Range = new RangeHeaderValue(0, probeEnd);

				using (var response = await SendWithConnectTimeout(
					request, ct).ConfigureAwait(false))
				{
					string resolvedUrl = GetResolvedUrl(response, uri);

					string eTag = GetETag(response);

					DateTimeOffset? lastModified = GetLastModified(response);

					if (response.StatusCode == HttpStatusCode.PartialContent)
					{
						// Range honored. Content-Range "/total" reveals the size.
						long? total = response.Content.Headers.ContentRange?.Length;

						if (total.HasValue && total.Value > 0)
						{
							return new ProbeResult(
								EAcquisitionMode.KnownSize,
								total.Value,
								resolvedUrl,
								eTag,
								lastModified);
						}

						// 206 but no total — resumable discovery.
						return new ProbeResult(
							EAcquisitionMode.RangeDiscovery,
							-1,
							resolvedUrl,
							eTag,
							lastModified);
					}

					if (response.IsSuccessStatusCode)
					{
						// 200 OK: range ignored. A Content-Length is still carried
						// for progress display, but the mode is Stream (ported).
						long total = -1;

						if (response.Content.Headers.ContentLength.HasValue
							&& response.Content.Headers.ContentLength.Value > 0)
						{
							total = response.Content.Headers.ContentLength.Value;
						}

						return new ProbeResult(
							EAcquisitionMode.Stream,
							total,
							resolvedUrl,
							eTag,
							lastModified);
					}

					if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
					{
						// Empty resource edge case (ported).
						return new ProbeResult(
							EAcquisitionMode.KnownSize,
							0,
							resolvedUrl,
							eTag,
							lastModified);
					}

					// Fatal probe errors (401/403/404/410, and anything else the
					// server volunteered): BeginAsync throws (spec §8).
					throw new HttpStatusException(
						(int)response.StatusCode,
						response.ReasonPhrase,
						uri.ToString());
				}
			}
		}

		/// <inheritdoc/>
		public async Task<RangeFetchResult> FetchRangeAsync(
			Uri uri,
			long startInclusive,
			long endInclusive,
			IPositionalSink sink,
			IProgress<long> chunkBytes,
			CancellationToken ct)
		{
			if (uri == null)
				throw new ArgumentNullException(nameof(uri));

			if (sink == null)
				throw new ArgumentNullException(nameof(sink));

			if (endInclusive < startInclusive)
				throw new ArgumentOutOfRangeException(
					nameof(endInclusive),
					"Range end is before its start.");

			using (var request = CreateRequest(HttpMethod.Get, uri, ranged: true))
			{
				request.Headers.Range = new RangeHeaderValue(startInclusive, endInclusive);

				using (var response = await httpClient.SendAsync(
					request,
					HttpCompletionOption.ResponseHeadersRead,
					ct).ConfigureAwait(false))
				{
					// 416: requested range past EOF — RangeDiscovery terminator;
					// fatal inside a KnownSize map (classified by the pipeline, §8).
					if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
						return RangeFetchResult.RangeNotSatisfiable();

					// 200 OK: server ignored Range. Do NOT read the (potentially
					// huge) body — the runner escalates to the Stream pipeline
					// exactly once (spec §4.2 mid-download switch).
					if (response.StatusCode == HttpStatusCode.OK)
					{
						logger?.LogWarning(
							$"[FileTransferV2] Server returned 200 instead of 206 for " +
							$"range {startInclusive}-{endInclusive} of {uri}. " +
							"Signalling switch to the Stream pipeline.");

						return RangeFetchResult.FullContentInsteadOfRange();
					}

					if (response.StatusCode != HttpStatusCode.PartialContent)
					{
						throw new HttpStatusException(
							(int)response.StatusCode,
							response.ReasonPhrase,
							uri.ToString());
					}

				// 206 Partial Content. Validate Content-Range (§8: a
				// mismatched Content-Range.From is fatal).
				//
				// Some servers (e.g. nginx with proxy_force_ranges off) CLAMP
				// an out-of-range request to a short 206 instead of answering
				// 416: Content-Range then starts at the requested offset but
				// carries fewer bytes (or none). The clamping distinction is
				// made after the body length is known, below.
					if (response.Content.Headers.ContentRange != null
						&& response.Content.Headers.ContentRange.From.HasValue
						&& response.Content.Headers.ContentRange.From.Value != startInclusive)
					{
						throw new InvalidOperationException(
							$"Server returned unexpected byte range. Expected start: " +
							$"{startInclusive}, received: " +
							$"{response.Content.Headers.ContentRange.From}.");
					}

					long requestedSize = endInclusive - startInclusive + 1;

				long received = await StreamBodyToSink(
					response,
					sink,
					startInclusive,
					chunkBytes,
					ct).ConfigureAwait(false);

				if (received < requestedSize)
				{
					if (received == 0)
					{
						// Nothing arrived for a requested range: the server
						// clamped an out-of-range request to a short 206 (the
						// 416 variant observed on e.g. nginx with
						// proxy_force_ranges off). Treat it exactly like 416.
						return RangeFetchResult.RangeNotSatisfiable();
					}

					// Short read: EOF reached before the requested end.
					// FinalEnd is the inclusive offset of the last byte
					// actually received (-1 when nothing arrived).
					long finalEnd = startInclusive + received - 1;

					return RangeFetchResult.ShortRead(finalEnd, received);
				}

					return RangeFetchResult.Ok(endInclusive, received);
				}
			}
		}

		/// <inheritdoc/>
		public async Task<long> CopyBodyAsync(
			Uri uri,
			Stream destination,
			IProgress<long> bytesWritten,
			CancellationToken ct)
		{
			if (uri == null)
				throw new ArgumentNullException(nameof(uri));

			if (destination == null)
				throw new ArgumentNullException(nameof(destination));

			using (var request = CreateRequest(HttpMethod.Get, uri, ranged: false))
			using (var response = await httpClient.SendAsync(
				request,
				HttpCompletionOption.ResponseHeadersRead,
				ct).ConfigureAwait(false))
			{
				if (!response.IsSuccessStatusCode
					&& response.StatusCode != HttpStatusCode.PartialContent)
				{
					throw new HttpStatusException(
						(int)response.StatusCode,
						response.ReasonPhrase,
						uri.ToString());
				}

				byte[] buffer = bufferPool.Rent(settings.IoBufferSize);

				long total = 0;

				try
				{
					using (var responseStream = await response.Content
						.ReadAsStreamAsync().ConfigureAwait(false))
					{
						int read;

						while ((read = await responseStream
							.ReadAsync(buffer, 0, settings.IoBufferSize, ct)
							.ConfigureAwait(false)) > 0)
						{
							await destination
								.WriteAsync(buffer, 0, read, ct)
								.ConfigureAwait(false);

							total += read;

							bytesWritten?.Report(read);
						}

						await destination
							.FlushAsync(ct)
							.ConfigureAwait(false);
					}
				}
				finally
				{
					bufferPool.Return(buffer);
				}

				return total;
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			httpClient?.Dispose();
		}

		// ------------------------------------------------------------------
		// Internals
		// ------------------------------------------------------------------

		/// <summary>
		/// Streams the response body into the sink in IoBufferSize pieces so
		/// network and disk overlap per pooled buffer (spec §4.3). Returns the
		/// number of bytes written. Never buffers the whole range.
		/// </summary>
		private async Task<long> StreamBodyToSink(
			HttpResponseMessage response,
			IPositionalSink sink,
			long startInclusive,
			IProgress<long> chunkBytes,
			CancellationToken ct)
		{
			byte[] buffer = bufferPool.Rent(settings.IoBufferSize);

			long offset = startInclusive;

			try
			{
				using (var responseStream = await response.Content
					.ReadAsStreamAsync().ConfigureAwait(false))
				{
					int read;

					while ((read = await responseStream
						.ReadAsync(buffer, 0, settings.IoBufferSize, ct)
						.ConfigureAwait(false)) > 0)
					{
						await sink
							.WriteAsync(offset, buffer, read, ct)
							.ConfigureAwait(false);

						offset += read;

						chunkBytes?.Report(read);
					}
				}
			}
			finally
			{
				bufferPool.Return(buffer);
			}

			return offset - startInclusive;
		}

		private HttpRequestMessage CreateRequest(HttpMethod method, Uri uri, bool ranged)
		{
			var request = new HttpRequestMessage(method, uri);

			if (ranged)
			{
				// Ranged requests must receive identity-encoded bytes (S3 notes).
				request.Headers.TryAddWithoutValidation("Accept-Encoding", "identity");
			}

			if (extraHeaders != null)
			{
				foreach (KeyValuePair<string, string> header in extraHeaders)
				{
					if (string.IsNullOrEmpty(header.Key))
						continue;

					if (!request.Headers.TryAddWithoutValidation(header.Key, header.Value))
					{
						logger?.LogWarning(
							$"[FileTransferV2] Request header '{header.Key}' could not " +
							"be added; skipping it.");
					}
				}
			}

			return request;
		}

		/// <summary>
		/// Sends the request, acquiring response headers, with the connect
		/// timeout applied (spec §6: probe/connect only; the body has no global
		/// timeout). A connect timeout surfaces as <see cref="TimeoutException"/>
		/// so it is distinguishable from caller cancellation.
		/// </summary>
		private async Task<HttpResponseMessage> SendWithConnectTimeout(
			HttpRequestMessage request,
			CancellationToken ct)
		{
			int timeoutMs = settings.ConnectTimeoutMs;

			if (timeoutMs <= 0)
			{
				return await httpClient.SendAsync(
					request,
					HttpCompletionOption.ResponseHeadersRead,
					ct).ConfigureAwait(false);
			}

			using (var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
			{
				timeoutCts.CancelAfter(timeoutMs);

				try
				{
					return await httpClient.SendAsync(
						request,
						HttpCompletionOption.ResponseHeadersRead,
						timeoutCts.Token).ConfigureAwait(false);
				}
				catch (OperationCanceledException) when (!ct.IsCancellationRequested)
				{
					throw new TimeoutException(
						$"Connect to {request.RequestUri} exceeded {timeoutMs} ms.");
				}
			}
		}

		private static string GetResolvedUrl(HttpResponseMessage response, Uri fallback)
		{
			return response.RequestMessage?.RequestUri?.ToString() ?? fallback.ToString();
		}

		private static string GetETag(HttpResponseMessage response)
		{
			return response.Headers.ETag?.ToString();
		}

		private static DateTimeOffset? GetLastModified(HttpResponseMessage response)
		{
			return response.Content?.Headers?.LastModified;
		}
	}
}
