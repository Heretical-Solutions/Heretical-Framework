using System;
using System.IO;
using System.Threading;

using HereticalSolutions.AssetPipeline.Archives;

using HereticalSolutions.Networking.FileTransfer;

namespace HereticalSolutions.AssetPipeline.Remote
{
	/// <summary>
	/// Optional direct ranged-read archive source: an
	/// <see cref="IAssetArchive"/> view whose lazy reads map to HTTP range
	/// requests through the injected <see cref="IHttpRangeFetch"/> seam — no
	/// cache copy, no <see cref="ITransferClient"/> job.
	///
	/// <b>Latency caveat (why cache-first is the default):</b> opening a
	/// <see cref="FileArchive"/> reads the header eagerly and every payload
	/// stream de-frames blocks — each of those reads is an individual HTTP range
	/// request here. On a LAN/local server this is fine for inspecting or
	/// hot-patching archives; over a WAN the per-read latency dominates and
	/// <see cref="RemoteArchiveSource"/> (download once, read locally) is the
	/// correct choice. Use this source when the network is fast and the archive
	/// must NOT be materialized on disk.
	///
	/// Integrity note: this source performs the archive layer's checks only
	/// (header/directory xxHash64 at open, per-payload xxHash64 on read). The
	/// transport layer's whole-file checksum verification does not apply — the
	/// file is never downloaded whole.
	/// </summary>
	public sealed class RemoteRangedArchiveSource : IAssetArchiveSource
	{
		private readonly IHttpRangeFetch _fetch;

		private readonly ArchiveCodecRegistry _codecRegistry;

		/// <summary>
		/// Creates the source over a fetch seam; null = the default
		/// <see cref="HttpClientRangeFetch"/>.
		/// </summary>
		public RemoteRangedArchiveSource(
			IHttpRangeFetch fetch = null,
			ArchiveCodecRegistry codecRegistry = null)
		{
			_fetch = fetch ?? new HttpClientRangeFetch();

			_codecRegistry = codecRegistry ?? ArchiveCodecRegistry.CreateDefault();
		}

		/// <inheritdoc/>
		public IAssetArchive Open(ArchiveLocator locator)
		{
			if (!locator.IsUri)
			{
				throw new ArgumentException(
					"RemoteRangedArchiveSource requires a URI-form locator (ArchiveLocator.FromUri). " +
					"Use FileArchiveSource for local files.");
			}

			Uri uri = locator.Uri;

			long length = _fetch.GetLengthAsync(uri, CancellationToken.None)
				.ConfigureAwait(false)
				.GetAwaiter()
				.GetResult();

			// FileArchive's optional stream-factory seam (used by tests to
			// instrument reads) doubles as the injection point: a fresh ranged
			// stream per archive read, same ownership shape as FileStream.
			return new FileArchive(
				locator,
				_codecRegistry,
				() => new RemoteRangedStream(_fetch, uri, length));
		}
	}
}
