using System;
using System.Collections.Generic;
using System.Net;

namespace HereticalSolutions.AssetPipeline.Remote.Tests
{
	/// <summary>
	/// Loopback <see cref="HttpListener"/> server for the remote-archive
	/// tests: KnownSize behavior only — HEAD advertises Content-Length and an ETag; ranged GETs
	/// answer 206 with Content-Range; plain GETs answer 200 with the whole body.
	/// Request counters drive the cache-hit / resume assertions. A fixed port may
	/// be requested so a URL survives across simulated "process restarts"; pass 0
	/// for a free port.
	/// </summary>
	public sealed class RemoteArchiveTestServer : IDisposable
	{
		private readonly object _gate = new object();

		private readonly HttpListener _listener;

		private readonly byte[] _payload;

		private readonly int _perRangeDelayMs;

		private System.Threading.CancellationTokenSource _cts;

		private System.Threading.Tasks.Task _loop;

		private int _headRequestCount;

		private int _fullGetCount;

		private int _rangedGetCount;

		private long _bytesServedViaRanges;

		private List<long> _rangeStarts = new List<long>();

		private RemoteArchiveTestServer(byte[] payload, int port, int perRangeDelayMs)
		{
			_payload = payload;
			_perRangeDelayMs = perRangeDelayMs;

			Url = $"http://localhost:{port}/archive.ap3";

			_listener = new HttpListener();

			_listener.Prefixes.Add($"http://localhost:{port}/");
		}

		/// <summary>The archive URL (fixed path <c>/archive.ap3</c>).</summary>
		public string Url { get; }

		/// <summary>The bytes served.</summary>
		public byte[] Payload
		{
			get { return _payload; }
		}

		/// <summary>HEAD request count.</summary>
		public int HeadRequestCount
		{
			get { lock (_gate) { return _headRequestCount; } }
		}

		/// <summary>Unranged (full-body) GET count.</summary>
		public int FullGetCount
		{
			get { lock (_gate) { return _fullGetCount; } }
		}

		/// <summary>Ranged GET count.</summary>
		public int RangedGetCount
		{
			get { lock (_gate) { return _rangedGetCount; } }
		}

		/// <summary>Total GET count (ranged + full).</summary>
		public int TotalGetCount
		{
			get { lock (_gate) { return _rangedGetCount + _fullGetCount; } }
		}

		/// <summary>Total bytes served across all ranged GETs (resume accounting).</summary>
		public long BytesServedViaRanges
		{
			get { lock (_gate) { return _bytesServedViaRanges; } }
		}

		/// <summary>Snapshot of the start offsets of all ranged GETs served so far.</summary>
		public List<long> GetRangeStarts()
		{
			lock (_gate)
			{
				return new List<long>(_rangeStarts);
			}
		}

		/// <summary>Resets all request counters (not the payload or the URL).</summary>
		public void ResetCounters()
		{
			lock (_gate)
			{
				_headRequestCount = 0;
				_fullGetCount = 0;
				_rangedGetCount = 0;
				_bytesServedViaRanges = 0;
				_rangeStarts = new List<long>();
			}
		}

		/// <summary>
		/// Creates and starts a server; returns null when the listener cannot
		/// start (skip gracefully).
		/// </summary>
		public static RemoteArchiveTestServer TryStart(
			byte[] payload,
			int port = 0,
			int perRangeDelayMs = 0)
		{
			if (port == 0)
				port = GetFreePort();

			RemoteArchiveTestServer server = null;

			try
			{
				server = new RemoteArchiveTestServer(payload, port, perRangeDelayMs);

				server._listener.Start();

				server._cts = new System.Threading.CancellationTokenSource();

				server._loop = System.Threading.Tasks.Task.Run(
					() => server.AcceptLoopAsync(server._cts.Token));

				return server;
			}
			catch
			{
				try
				{
					server?._listener.Close();
				}
				catch
				{
				}

				return null;
			}
		}

		public void Stop()
		{
			try { _cts?.Cancel(); } catch { }

			try { _listener.Stop(); } catch { }
		}

		public void Dispose()
		{
			Stop();

			try { _listener.Close(); } catch { }

			_cts?.Dispose();
		}

		private async System.Threading.Tasks.Task AcceptLoopAsync(
			System.Threading.CancellationToken token)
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

				_ = System.Threading.Tasks.Task.Run(() => HandleRequest(context));
			}
		}

		private void HandleRequest(HttpListenerContext context)
		{
			try
			{
				HttpListenerRequest request = context.Request;

				HttpListenerResponse response = context.Response;

				response.Headers["Accept-Ranges"] = "bytes";

				response.Headers["ETag"] = "\"ap3-test-v1\"";

				bool isHead = string.Equals(
					request.HttpMethod, "HEAD", StringComparison.OrdinalIgnoreCase);

				if (isHead)
				{
					lock (_gate) { _headRequestCount++; }

					response.ContentLength64 = _payload.Length;

					response.StatusCode = 200;

					response.OutputStream.Close();

					return;
				}

				string rangeHeader = request.Headers["Range"];

				if (TryParseRange(rangeHeader, _payload.Length, out long from, out long to))
				{
					long length = to - from + 1;

					lock (_gate)
					{
						_rangedGetCount++;
						_rangeStarts.Add(from);
						_bytesServedViaRanges += length;
					}

					if (_perRangeDelayMs > 0)
						System.Threading.Thread.Sleep(_perRangeDelayMs);

					response.StatusCode = 206;

					response.Headers["Content-Range"] = $"bytes {from}-{to}/{_payload.Length}";

					response.ContentLength64 = length;

					response.OutputStream.Write(_payload, (int)from, (int)length);

					response.OutputStream.Close();

					return;
				}

				lock (_gate) { _fullGetCount++; }

				response.StatusCode = 200;

				response.ContentLength64 = _payload.Length;

				response.OutputStream.Write(_payload, 0, _payload.Length);

				response.OutputStream.Close();
			}
			catch
			{
				// Best-effort test server; swallow per-request errors.
				try { context.Response.Abort(); } catch { }
			}
		}

		/// <summary>
		/// Parses a single-range "bytes=from-to" header, clamping the upper bound
		/// to the payload end.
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
