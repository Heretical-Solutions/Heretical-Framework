using System;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.AssetPipeline.Remote
{
	/// <summary>
	/// Minimal seam for HTTP ranged fetches, consumed by
	/// <see cref="RemoteRangedArchiveSource"/>. Injected so tests (and hosts with
	/// custom transports) can substitute their own fetcher; the default
	/// implementation is <see cref="HttpClientRangeFetch"/>.
	/// </summary>
	public interface IHttpRangeFetch
	{
		/// <summary>
		/// Total length of the resource in bytes (the HEAD/probe length).
		/// </summary>
		Task<long> GetLengthAsync(Uri uri, CancellationToken cancellationToken);

		/// <summary>
		/// Fetches exactly <paramref name="count"/> bytes starting at
		/// <paramref name="offset"/> (an HTTP <c>Range: bytes=offset-(offset+count-1)</c>
		/// request). The returned array is exactly <paramref name="count"/> long
		/// unless EOF truncates it (fewer bytes remaining than requested).
		/// Throws on transport errors or non-range answers.
		/// </summary>
		Task<byte[]> FetchAsync(Uri uri, long offset, int count, CancellationToken cancellationToken);
	}
}
