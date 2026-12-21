using System;

using UnityEngine;

namespace HereticalSolutions.Networking.FileTransfer.Unity.Editor
{
	/// <summary>
	/// Formatting/coloring helpers for the file transfer editor window.
	/// Snapshot-only presentation (spec §10): everything here consumes
	/// immutable <see cref="TransferSnapshot"/> data.
	/// </summary>
	internal static class TransferFormatting
	{
		/// <summary>Human-readable byte count ("512 B", "1.5 MB", ...).</summary>
		public static string FormatBytes(long bytes)
		{
			if (bytes < 0)
				return "—";

			string[] units = { "B", "KB", "MB", "GB", "TB" };

			double value = bytes;

			int unit = 0;

			while (value >= 1024.0 && unit < units.Length - 1)
			{
				value /= 1024.0;

				unit++;
			}

			return unit == 0
				? $"{bytes} {units[unit]}"
				: $"{value:0.##} {units[unit]}";
		}

		/// <summary>Human-readable transfer rate ("1.5 MB/s"); em dash when zero.</summary>
		public static string FormatSpeed(long bytesPerSecond)
		{
			return bytesPerSecond > 0
				? FormatBytes(bytesPerSecond) + "/s"
				: "—";
		}

		/// <summary>
		/// ETA from the sliding-window speed; em dash when indeterminate
		/// (unknown size, stalled, or finished).
		/// </summary>
		public static string FormatEta(TransferSnapshot snapshot)
		{
			if (snapshot.TotalBytes <= 0
				|| snapshot.BytesPerSecond <= 0
				|| snapshot.BytesDownloaded >= snapshot.TotalBytes)
			{
				return "—";
			}

			long remainingBytes = snapshot.TotalBytes - snapshot.BytesDownloaded;

			double seconds = (double)remainingBytes / snapshot.BytesPerSecond;

			var span = TimeSpan.FromSeconds(seconds);

			return span.TotalHours >= 1.0
				? span.ToString(@"h\:mm\:ss")
				: span.ToString(@"m\:ss");
		}

		/// <summary>Status tint for the job list state label.</summary>
		public static Color StatusColor(ETransferStatus status)
		{
			switch (status)
			{
				case ETransferStatus.Completed:
					return new Color(0.35f, 0.85f, 0.35f);

				case ETransferStatus.Failed:
					return new Color(0.95f, 0.30f, 0.25f);

				case ETransferStatus.Cancelled:
					return new Color(0.95f, 0.65f, 0.20f);

				case ETransferStatus.Paused:
					return new Color(0.95f, 0.85f, 0.30f);

				case ETransferStatus.Downloading:
					return new Color(0.30f, 0.65f, 1.00f);

				default:
					return Color.white;
			}
		}

		/// <summary>Chunk-cell tint for the chunk map visualization.</summary>
		public static Color ChunkStateColor(EChunkState state)
		{
			switch (state)
			{
				case EChunkState.Written:
					return new Color(0.30f, 0.80f, 0.35f);

				case EChunkState.InFlight:
					return new Color(0.30f, 0.65f, 1.00f);

				case EChunkState.Failed:
					return new Color(0.95f, 0.30f, 0.25f);

				case EChunkState.Cancelled:
					return new Color(0.60f, 0.55f, 0.50f);

				case EChunkState.Pending:
				default:
					return new Color(0.28f, 0.28f, 0.28f);
			}
		}

		/// <summary>True for states in which pause/resume/cancel no longer apply.</summary>
		public static bool IsTerminal(ETransferStatus status)
		{
			return status == ETransferStatus.Completed
				|| status == ETransferStatus.Failed
				|| status == ETransferStatus.Cancelled;
		}
	}
}
