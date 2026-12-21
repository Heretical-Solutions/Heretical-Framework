using HereticalSolutions.Networking.FileTransfer;

namespace HereticalSolutions.AssetPipeline.Remote
{
	/// <summary>
	/// Settings for <see cref="RemoteArchiveSource"/>.
	/// </summary>
	public sealed class RemoteArchiveSettings
	{
		/// <summary>
		/// Local directory holding downloaded archives (content-addressed file
		/// names, one per distinct remote URI) and the persisted cache index
		/// (<c>cache-index.json</c>). Required.
		/// </summary>
		public string CacheDirectory;

		/// <summary>
		/// Optional host-pinned expected checksum (hex string; algorithm per
		/// <see cref="ExpectedChecksumType"/>) of the remote archive. When
		/// supplied it is passed to the transfer layer, which verifies the
		/// finished download against it (a mismatch deletes the file and fails
		/// the job). Also recorded in the cache index, so a
		/// later open with a different expectation refetches instead of reusing
		/// the cached copy. Null = trust-on-first-use: the transport-verified
		/// SHA-256 observed at download time is recorded and bound to the cache
		/// entry.
		/// </summary>
		public string ExpectedChecksum;

		/// <summary>
		/// Algorithm for <see cref="ExpectedChecksum"/>. Only consulted when an
		/// expected checksum is supplied.
		/// </summary>
		public EChecksumType ExpectedChecksumType = EChecksumType.Sha256;

		/// <summary>
		/// Interval between snapshot polls while awaiting transfer completion, in
		/// milliseconds. Purely a handle <c>Progress</c> update granularity.
		/// </summary>
		public int ProgressPollIntervalMs = 10;
	}
}
