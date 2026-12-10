using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Transport handler for one URL scheme family (http+https built in; FTP may
	/// return later as a plugin — D1). Streams through pooled buffers into a
	/// positional sink; never buffers a whole chunk in memory (spec §4.3).
	/// </summary>
	public interface IProtocolHandler : IDisposable
	{
		/// <summary>Whether this handler can serve the given URI.</summary>
		bool CanHandle(Uri uri);

		/// <summary>
		/// Detects the acquisition mode (HEAD → ranged GET decision tree).
		/// Throws on fatal probe errors (404/403/401/410, DNS/TLS/connect timeout).
		/// </summary>
		Task<ProbeResult> ProbeAsync(Uri uri, long probeLength, CancellationToken ct);

		/// <summary>
		/// Streams a byte range into the sink through pooled buffers.
		/// Returns an outcome struct; never buffers the whole range in memory.
		/// </summary>
		Task<RangeFetchResult> FetchRangeAsync(
			Uri uri, long startInclusive, long endInclusive,
			IPositionalSink sink, IProgress<long> chunkBytes,
			CancellationToken ct);

		/// <summary>Whole-body copy for Stream mode. Returns total bytes written.</summary>
		Task<long> CopyBodyAsync(
			Uri uri, Stream destination,
			IProgress<long> bytesWritten, CancellationToken ct);
	}
}
