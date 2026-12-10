namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Client-wide transfer settings (spec §6, with the D6 checksum-default amendment).
	/// </summary>
	public sealed class FileTransferSettings
	{
		/// <summary>Chunk size for ranged pipelines. Was 1 MB in the legacy module.</summary>
		public int ChunkSizeBytes = 4 * 1024 * 1024;

		/// <summary>Maximum concurrent in-flight fetches per job.</summary>
		public int MaxChannels = 4;

		/// <summary>Pooled network→disk buffer size, one rent per active channel.</summary>
		public int IoBufferSize = 128 * 1024;

		/// <summary>Per-chunk retry budget for retryable outcomes (spec §8).</summary>
		public int MaxChunkRetries = 3;

		/// <summary>Cap for the exponential retry backoff (2^n s + jitter).</summary>
		public int MaxRetryDelayMs = 30_000;

		/// <summary>
		/// Connect timeout for probe/connect only. The body has no global timeout
		/// (a whole-body timeout was the legacy "30 s kills big downloads" bug).
		/// </summary>
		public int ConnectTimeoutMs = 15_000;

		/// <summary>Client-wide default for <see cref="TransferRequest.AllowStreamFallback"/>.</summary>
		public bool AllowStreamFallback = true;

		/// <summary>Master switch for checkpoint writes (KnownSize/RangeDiscovery only).</summary>
		public bool WriteCheckpoints = true;

		/// <summary>
		/// Minimum interval between checkpoint writes while dirty. Unconditional writes
		/// still happen on pause / cancel / finalize.
		/// </summary>
		public int CheckpointMinIntervalMs = 500;

		/// <summary>User-Agent header; null/empty suppresses it.</summary>
		public string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36";

		/// <summary>
		/// Client-wide default checksum algorithm (D6: SHA256 default, MD5 selectable,
		/// None available). A <see cref="TransferRequest.ChecksumType"/> other than
		/// <see cref="EChecksumType.None"/> overrides this for that request.
		/// </summary>
		public EChecksumType ChecksumType = EChecksumType.Sha256;
	}
}
