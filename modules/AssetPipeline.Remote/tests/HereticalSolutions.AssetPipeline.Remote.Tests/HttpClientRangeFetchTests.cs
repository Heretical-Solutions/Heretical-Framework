using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Remote.Tests
{
	/// <summary>
	/// Direct tests for the default ranged-fetch implementation: the HEAD
	/// content-length probe and the rejection of servers that do not honour
	/// ranged requests. Loopback integration; skips gracefully when
	/// HttpListener is unavailable.
	/// </summary>
	[TestFixture]
	public class HttpClientRangeFetchTests
	{
		[Test]
		public async Task GetLengthAsync_ReportsContentLength()
		{
			byte[] payload = new byte[4096];

			using (NonRangingServer server = NonRangingServer.TryStart(payload))
			{
				if (server == null)
				{
					Assert.Inconclusive("HttpListener unavailable on this host.");
					return;
				}

				using (var fetch = new HttpClientRangeFetch())
				{
					long length = await fetch
						.GetLengthAsync(new Uri(server.Url), CancellationToken.None)
						.ConfigureAwait(false);

					Assert.AreEqual(payload.Length, length);
				}
			}
		}

		[Test]
		public async Task FetchAsync_NonRangingServer_Throws()
		{
			byte[] payload = new byte[4096];

			using (NonRangingServer server = NonRangingServer.TryStart(payload))
			{
				if (server == null)
				{
					Assert.Inconclusive("HttpListener unavailable on this host.");
					return;
				}

				using (var fetch = new HttpClientRangeFetch())
				{
					Assert.ThrowsAsync<InvalidOperationException>(
						() => fetch.FetchAsync(
							new Uri(server.Url), 0, 100, CancellationToken.None));
				}
			}
		}

		[Test]
		public void FetchAsync_NonPositiveCount_ReturnsEmptyWithoutRequest()
		{
			using (var fetch = new HttpClientRangeFetch())
			{
				byte[] result = fetch
					.FetchAsync(new Uri("http://localhost:1/unused"), 0, 0, CancellationToken.None)
					.ConfigureAwait(false)
					.GetAwaiter()
					.GetResult();

				Assert.AreEqual(0, result.Length);
			}
		}

		/// <summary>
		/// Minimal loopback server that always answers 200 with the whole body,
		/// even for ranged requests: it does not honour Range. HEAD advertises
		/// Content-Length. Returns null when the listener cannot start (skip
		/// gracefully).
		/// </summary>
		private sealed class NonRangingServer : IDisposable
		{
			private readonly HttpListener _listener;

			private readonly byte[] _payload;

			private CancellationTokenSource _cts;

			private NonRangingServer(byte[] payload, int port)
			{
				_payload = payload;

				_listener = new HttpListener();

				_listener.Prefixes.Add($"http://localhost:{port}/");
			}

			public string Url { get; private set; }

			public static NonRangingServer TryStart(byte[] payload)
			{
				var probe = new TcpListener(IPAddress.Loopback, 0);

				probe.Start();

				int port = ((IPEndPoint)probe.LocalEndpoint).Port;

				probe.Stop();

				NonRangingServer server = new NonRangingServer(payload, port);

				try
				{
					server.Url = $"http://localhost:{port}/archive.ap3";

					server._listener.Start();

					server._cts = new CancellationTokenSource();

					_ = Task.Run(() => server.AcceptLoopAsync(server._cts.Token));

					return server;
				}
				catch
				{
					try { server._listener.Close(); } catch { }

					return null;
				}
			}

			private async Task AcceptLoopAsync(CancellationToken token)
			{
				while (!token.IsCancellationRequested && _listener.IsListening)
				{
					HttpListenerContext context;

					try
					{
						context = await _listener.GetContextAsync().ConfigureAwait(false);
					}
					catch
					{
						break; // listener stopped
					}

					_ = Task.Run(() => HandleRequest(context));
				}
			}

			private void HandleRequest(HttpListenerContext context)
			{
				try
				{
					HttpListenerResponse response = context.Response;

					response.ContentLength64 = _payload.Length;

					response.StatusCode = 200;

					if (!string.Equals(
						context.Request.HttpMethod, "HEAD", StringComparison.OrdinalIgnoreCase))
					{
						response.OutputStream.Write(_payload, 0, _payload.Length);
					}

					response.OutputStream.Close();
				}
				catch
				{
					// Best-effort test server; swallow per-request errors.
					try { context.Response.Abort(); } catch { }
				}
			}

			public void Dispose()
			{
				try { _cts?.Cancel(); } catch { }

				try { _listener.Stop(); } catch { }

				try { _listener.Close(); } catch { }

				_cts?.Dispose();
			}
		}
	}
}