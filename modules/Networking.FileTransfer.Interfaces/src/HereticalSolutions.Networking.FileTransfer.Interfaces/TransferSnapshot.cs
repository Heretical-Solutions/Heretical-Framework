using System;
using System.Collections.Generic;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Genuinely immutable, point-in-time view of a transfer job (spec §3, §4.7).
	/// Safe to read on any thread. The chunk map is copied on publish; consumers
	/// never observe half-updated job state.
	/// </summary>
	public sealed class TransferSnapshot
	{
		private readonly EChunkState[] chunkMap;

		/// <summary>Creates an immutable snapshot. The chunk map array is copied.</summary>
		public TransferSnapshot(
			string jobId,
			string url,
			string destinationPath,
			ETransferStatus status,
			EAcquisitionMode mode,
			long totalBytes,
			long bytesDownloaded,
			float progress,
			long bytesPerSecond,
			int chunksTotal,
			int chunksWritten,
			EChunkState[] chunkMap,
			bool resumable,
			string error)
		{
			JobId = jobId;
			Url = url;
			DestinationPath = destinationPath;
			Status = status;
			Mode = mode;
			TotalBytes = totalBytes;
			BytesDownloaded = bytesDownloaded;
			Progress = progress;
			BytesPerSecond = bytesPerSecond;
			ChunksTotal = chunksTotal;
			ChunksWritten = chunksWritten;

			this.chunkMap = chunkMap != null
				? (EChunkState[])chunkMap.Clone()
				: Array.Empty<EChunkState>();

			Resumable = resumable;
			Error = error;
		}

		/// <summary>Unique job id assigned by the client.</summary>
		public string JobId { get; }

		/// <summary>Requested URL.</summary>
		public string Url { get; }

		/// <summary>Destination file path.</summary>
		public string DestinationPath { get; }

		/// <summary>Current lifecycle status.</summary>
		public ETransferStatus Status { get; }

		/// <summary>Detected acquisition mode.</summary>
		public EAcquisitionMode Mode { get; }

		/// <summary>Total bytes; -1 while unknown (RangeDiscovery before terminator).</summary>
		public long TotalBytes { get; }

		/// <summary>Bytes written to the destination file so far.</summary>
		public long BytesDownloaded { get; }

		/// <summary>0..1, or -1 = indeterminate (size unknown).</summary>
		public float Progress { get; }

		/// <summary>Sliding-window transfer rate (not lifetime average).</summary>
		public long BytesPerSecond { get; }

		/// <summary>Total chunks in the current chunk map (grows during RangeDiscovery).</summary>
		public int ChunksTotal { get; }

		/// <summary>Chunks fully written to storage.</summary>
		public int ChunksWritten { get; }

		/// <summary>
		/// Compact per-chunk state map for visualization. Immutable by construction
		/// (copied on publish; the stored array is never handed out or mutated).
		/// </summary>
		public IReadOnlyList<EChunkState> ChunkMap
		{
			get { return chunkMap; }
		}

		/// <summary>False for Stream mode (never resumable, never checkpointed).</summary>
		public bool Resumable { get; }

		/// <summary>Populated on terminal failures.</summary>
		public string Error { get; }
	}
}
