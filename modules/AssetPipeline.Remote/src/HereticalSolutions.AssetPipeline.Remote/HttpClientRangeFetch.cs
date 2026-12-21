using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.AssetPipeline.Remote
{
	/// <summary>
	/// Default <see cref="IHttpRangeFetch"/> over <see cref="HttpClient"/> with
	/// <c>Range</c> headers. One shared client serves all requests
	/// (thread-safe). Requires the server to honor ranged requests (206);
	/// non-range answers throw.
	/// </summary>
	public sealed class HttpClientRangeFetch : IHttpRangeFetch, IDisposable
	{
		private readonly HttpClient _client;

		/// <summary>Creates the fetcher with a default <see cref="HttpClient"/>.</summary>
		public HttpClientRangeFetch()
		{
			_client = new HttpClient();
		}

		/// <inheritdoc/>
		public async Task<long> GetLengthAsync(Uri uri, CancellationToken cancellationToken)
		{
			using (var request = new HttpRequestMessage(HttpMethod.Head, uri))
			using (HttpResponseMessage response = await _client
				.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
				.ConfigureAwait(false))
			{
				response.EnsureSuccessStatusCode();

				long? length = response.Content.Headers.ContentLength;

				if (!length.HasValue)
				{
					throw new InvalidOperationException(
						"The server did not report a content length for '" + uri + "'.");
				}

				return length.Value;
			}
		}

		/// <inheritdoc/>
		public async Task<byte[]> FetchAsync(Uri uri, long offset, int count, CancellationToken cancellationToken)
		{
			if (count <= 0)
				return new byte[0];

			using (var request = new HttpRequestMessage(HttpMethod.Get, uri))
			{
				request.Headers.Range = new RangeHeaderValue(offset, offset + count - 1);

				using (HttpResponseMessage response = await _client
					.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
					.ConfigureAwait(false))
				{
					if (response.StatusCode != System.Net.HttpStatusCode.PartialContent)
					{
						throw new InvalidOperationException(
							"The server answered a ranged request with "
							+ (int)response.StatusCode + " (" + response.StatusCode
							+ ") instead of 206 for '" + uri + "'.");
					}

					// ConfigureAwait(false) everywhere: RemoteRangedStream consumes
					// this synchronously (GetAwaiter().GetResult()), so no await
					// may capture a caller's SynchronizationContext (Unity main
					// thread) — that would deadlock.
					byte[] body = await response.Content
						.ReadAsByteArrayAsync()
						.ConfigureAwait(false);

					if (body.Length > count)
					{
						// Overlong answer: clamp to the requested window.
						var clamped = new byte[count];
						Array.Copy(body, clamped, count);
						return clamped;
					}

					return body;
				}
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			_client.Dispose();
		}
	}
}
