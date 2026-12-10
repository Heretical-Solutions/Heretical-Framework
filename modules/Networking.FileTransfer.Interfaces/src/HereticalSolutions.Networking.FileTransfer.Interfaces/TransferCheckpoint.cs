using System;
using System.Collections.Generic;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Versioned checkpoint DTO — the in-memory form of the <c>.ftxmeta</c> file
	/// (spec §7 schema). Serialization is behind <see cref="ICheckpointSerializer"/>
	/// (the swap seam; see the D2 amendment note on <c>CheckpointJsonSerializer</c>).
	/// </summary>
	public sealed class TransferCheckpoint
	{
		/// <summary>Current checkpoint schema version. Older versions are rejected on read.</summary>
		public const int CurrentVersion = 2;

		/// <summary>Schema version. Always <see cref="CurrentVersion"/> on write.</summary>
		public int Version = CurrentVersion;

		/// <summary>Originally requested URL.</summary>
		public string Url;

		/// <summary>Final URL after redirects (surfaced by the probe).</summary>
		public string ResolvedUrl;

		/// <summary>Destination file path.</summary>
		public string DestinationPath;

		/// <summary>
		/// Acquisition mode. Only KnownSize / RangeDiscovery are ever persisted;
		/// Stream jobs never write a checkpoint (§7).
		/// </summary>
		public EAcquisitionMode Mode;

		/// <summary>Total bytes; -1 while unknown (RangeDiscovery before terminator).</summary>
		public long TotalBytes = -1;

		/// <summary>
		/// RangeDiscovery only: true once the terminator has been observed and
		/// <see cref="TotalBytes"/> is final.
		/// </summary>
		public bool DiscoveryComplete;

		/// <summary>Expected whole-file checksum (optional).</summary>
		public string ExpectedChecksum;

		/// <summary>Checksum algorithm for <see cref="ExpectedChecksum"/>.</summary>
		public EChecksumType ChecksumType = EChecksumType.Sha256;

		/// <summary>Job creation timestamp (UTC).</summary>
		public DateTimeOffset CreatedUtc;

		/// <summary>Last checkpoint update timestamp (UTC).</summary>
		public DateTimeOffset UpdatedUtc;

		/// <summary>Chunk map with per-chunk written flags.</summary>
		public List<CheckpointChunkEntry> Chunks = new List<CheckpointChunkEntry>();
	}
}
