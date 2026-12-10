namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Result of a protocol probe (spec §4.3). Immutable.
	/// </summary>
	public readonly struct ProbeResult
	{
		/// <summary>Creates a probe result.</summary>
		public ProbeResult(
			EAcquisitionMode mode,
			long totalBytes,
			string resolvedUrl,
			string eTag = null,
			System.DateTimeOffset? lastModified = null)
		{
			Mode = mode;
			TotalBytes = totalBytes;
			ResolvedUrl = resolvedUrl;
			ETag = eTag;
			LastModified = lastModified;
		}

		/// <summary>Detected acquisition mode.</summary>
		public EAcquisitionMode Mode { get; }

		/// <summary>Total bytes; -1 while unknown.</summary>
		public long TotalBytes { get; }

		/// <summary>Final URL after redirects.</summary>
		public string ResolvedUrl { get; }

		/// <summary>ETag captured for resume validation (R2); null when absent.</summary>
		public string ETag { get; }

		/// <summary>Last-Modified captured for resume validation (R2); null when absent.</summary>
		public System.DateTimeOffset? LastModified { get; }
	}
}
