using System;
using System.Net;

namespace HereticalSolutions.Networking.FileTransfer.Tests
{
	/// <summary>
	/// Loopback <see cref="HttpListener"/> test server (test plan §1.2) — the
	/// legacy DownloadTestServer behaviors ported into the Tests assembly,
	/// plus Flaky (10% 500s on ranged requests), MisconfiguredRange (accepts
	/// Range at probe, answers 200 to later ranged GETs — drives the
	/// mid-download switch over a real socket) and a one-shot 302 redirect.
	/// </summary>
	public sealed class LoopbackServer : IDisposable
	{
		public enum EBehavior
		{
			/// <summary>HEAD Content-Length; ranged GET 206 with total (KnownSize).</summary>
			KnownSize,

			/// <summary>206 without total; 416 past EOF (RangeDiscovery).</summary>
			RangeDiscoveryNoLength,

			/// <summary>200 chunked, Range ignored (Stream).</summary>
			Chunked200NoLength,

			/// <summary>206 probe, 200 to later ranged GETs (mid-download switch).</summary>
			MisconfiguredRange,

			/// <summary>KnownSize plus random 500s on ~10% of ranged requests.</summary>
			Flaky
		}

		private readonly HttpListener listener;

		private readonly byte[] payload;

		private readonly EBehavior behavior;

		private readonly Random random = new Random(777);

		private System.Threading.CancellationTokenSource cts;

		private System.Threading.Tasks.Task loop;

		private bool redirectConsumed;

		private LoopbackServer(EBehavior behavior, int sizeBytes, int port)
		{
			this.behavior = behavior;

			payload = TempScope.Pattern(sizeBytes);

			Url = $"http://localhost:{port}/testfile.bin";

			RedirectUrl = $"http://localhost:{port}/redirect";

			listener = new HttpListener();

			listener.Prefixes.Add($"http://localhost:{port}/");
		}

		/// <summary>The download URL.</summary>
		public string Url { get; }

		/// <summary>A one-shot 302 target that redirects to <see cref="Url"/> once.</summary>
		public string RedirectUrl { get; }

		/// <summary>The deterministic payload bytes served.</summary>
		public byte[] Payload
		{
			get { return payload; }
		}

		/// <summary>
		/// Creates and starts a server; returns null when the listener cannot
		/// start (skip gracefully — test plan R4).
		/// </summary>
		public static LoopbackServer TryStart(EBehavior behavior, int sizeBytes = 64 * 1024)
		{
			LoopbackServer server = null;

			try
			{
				server = new LoopbackServer(behavior, sizeBytes, GetFreePort());

				server.listener.Start();

				server.cts = new System.Threading.CancellationTokenSource();

				server.loop = System.Threading.Tasks.Task.Run(
					() => server.AcceptLoopAsync(server.cts.Token));

				return server;
			}
			catch
			{
				try
				{
					server?.listener.Close();
				}
				catch
				{
				}

				return null;
			}
		}

		public void Stop()
		{
			try { cts?.Cancel(); } catch { }

			try { listener.Stop(); } catch { }
		}

		public void Dispose()
		{
			Stop();

			try { listener.Close(); } catch { }

			cts?.Dispose();
		}

		private async System.Threading.Tasks.Task AcceptLoopAsync(
			System.Threading.CancellationToken token)
		{
			while (!token.IsCancellationRequested && listener.IsListening)
			{
				HttpListenerContext context;

				try
				{
					context = await listener.GetContextAsync().ConfigureAwait(false);
				}
				catch
				{
					break; // listener stopped
				}

				_ = System.Threading.Tasks.Task.Run(() => HandleRequest(context));
			}
		}

		private void HandleRequest(HttpListenerContext context)
		{
			try
			{
				HttpListenerRequest request = context.Request;

				HttpListenerResponse response = context.Response;

				// One-shot redirect (probe decision-tree test).
				if (request.Url.AbsolutePath == "/redirect" && !redirectConsumed)
				{
					redirectConsumed = true;

					response.StatusCode = 302;

					response.Headers["Location"] = Url;

					response.OutputStream.Close();

					return;
				}

				bool isHead = string.Equals(
					request.HttpMethod, "HEAD", StringComparison.OrdinalIgnoreCase);

				string rangeHeader = request.Headers["Range"];

				switch (behavior)
				{
					case EBehavior.KnownSize:
					case EBehavior.Flaky:
						ServeKnownSize(response, isHead, rangeHeader, behavior == EBehavior.Flaky);
						break;

					case EBehavior.RangeDiscoveryNoLength:
						ServeRangeDiscovery(response, isHead, rangeHeader);
						break;

					case EBehavior.MisconfiguredRange:
						ServeMisconfigured(response, isHead, rangeHeader);
						break;

					default:
						ServeChunked200(response, isHead);
						break;
				}
			}
			catch
			{
				// Best-effort test server; swallow per-request errors.
				try { context.Response.Abort(); } catch { }
			}
		}

		private void ServeKnownSize(
			HttpListenerResponse response,
			bool isHead,
			string rangeHeader,
			bool flaky)
		{
			response.Headers["Accept-Ranges"] = "bytes";

			if (isHead)
			{
				response.ContentLength64 = payload.Length;

				response.StatusCode = 200;

				response.OutputStream.Close();

				return;
			}

			if (TryParseRange(rangeHeader, payload.Length, out long from, out long to))
			{
				if (flaky && random.Next(100) < 10)
				{
					response.StatusCode = 500;

					response.OutputStream.Close();

					return;
				}

				long length = to - from + 1;

				response.StatusCode = 206;

				response.Headers["Content-Range"] = $"bytes {from}-{to}/{payload.Length}";

				response.ContentLength64 = length;

				response.OutputStream.Write(payload, (int)from, (int)length);

				response.OutputStream.Close();

				return;
			}

			response.StatusCode = 200;

			response.ContentLength64 = payload.Length;

			response.OutputStream.Write(payload, 0, payload.Length);

			response.OutputStream.Close();
		}

		private void ServeRangeDiscovery(
			HttpListenerResponse response,
			bool isHead,
			string rangeHeader)
		{
			response.Headers["Accept-Ranges"] = "bytes";

			if (isHead)
			{
				// No Content-Length advertised.
				response.StatusCode = 200;

				response.OutputStream.Close();

				return;
			}

			if (TryParseRange(rangeHeader, payload.Length, out long from, out long to))
			{
				if (from >= payload.Length)
				{
					// Past EOF -> 416 terminator.
					response.StatusCode = 416;

					response.Headers["Content-Range"] = $"bytes */{payload.Length}";

					response.OutputStream.Close();

					return;
				}

				long length = to - from + 1;

				response.StatusCode = 206;

				// Deliberately omit the total ("/*") so the client stays in
				// discovery mode.
				response.Headers["Content-Range"] = $"bytes {from}-{to}/*";

				response.ContentLength64 = length;

				response.OutputStream.Write(payload, (int)from, (int)length);

				response.OutputStream.Close();

				return;
			}

			response.StatusCode = 200;

			response.OutputStream.Write(payload, 0, payload.Length);

			response.OutputStream.Close();
		}

		private void ServeMisconfigured(
			HttpListenerResponse response,
			bool isHead,
			string rangeHeader)
		{
			if (isHead)
			{
				// Claims range support at the probe...
				response.Headers["Accept-Ranges"] = "bytes";

				response.ContentLength64 = payload.Length;

				response.StatusCode = 200;

				response.OutputStream.Close();

				return;
			}

			if (rangeHeader != null && !misconfiguredProbeDone)
			{
				// ...honors the first ranged request (the probe decision tree
				// treats this as KnownSize via Content-Range total)...
				misconfiguredProbeDone = true;

				if (TryParseRange(rangeHeader, payload.Length, out long from, out long to))
				{
					long length = to - from + 1;

					response.StatusCode = 206;

					response.Headers["Content-Range"] = $"bytes {from}-{to}/{payload.Length}";

					response.ContentLength64 = length;

					response.OutputStream.Write(payload, (int)from, (int)length);

					response.OutputStream.Close();

					return;
				}
			}

			// ...then answers every later request with 200 (mid-download switch).
			response.StatusCode = 200;

			response.ContentLength64 = payload.Length;

			if (!isHead)
				response.OutputStream.Write(payload, 0, payload.Length);

			response.OutputStream.Close();
		}

		private bool misconfiguredProbeDone;

		private void ServeChunked200(HttpListenerResponse response, bool isHead)
		{
			response.SendChunked = true;

			response.StatusCode = 200;

			if (isHead)
			{
				response.OutputStream.Close();

				return;
			}

			const int chunk = 64 * 1024;

			int offset = 0;

			while (offset < payload.Length)
			{
				int n = Math.Min(chunk, payload.Length - offset);

				response.OutputStream.Write(payload, offset, n);

				offset += n;
			}

			response.OutputStream.Close();
		}

		/// <summary>
		/// Parses a single-range "bytes=from-to" header, clamping the upper
		/// bound to the payload end (ported from the legacy test server).
		/// </summary>
		private static bool TryParseRange(string header, long size, out long from, out long to)
		{
			from = 0;

			to = size - 1;

			if (string.IsNullOrEmpty(header)
				|| !header.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}

			string spec = header.Substring("bytes=".Length);

			int dash = spec.IndexOf('-');

			if (dash < 0)
				return false;

			if (!long.TryParse(spec.Substring(0, dash), out from))
				return false;

			string toString = spec.Substring(dash + 1);

			if (string.IsNullOrEmpty(toString))
			{
				to = size - 1;
			}
			else if (!long.TryParse(toString, out to))
			{
				return false;
			}

			if (to > size - 1)
				to = size - 1;

			return true;
		}

		private static int GetFreePort()
		{
			var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);

			listener.Start();

			int port = ((IPEndPoint)listener.LocalEndpoint).Port;

			listener.Stop();

			return port;
		}
	}
}
