using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Versioned, atomic <c>.ftxmeta</c> checkpoint store (spec §7).
	/// Writes go to <c>&lt;name&gt;.ftxmeta.tmp</c> first and are then moved over the
	/// target (atomic replace), so a crash never leaves a half-written checkpoint.
	/// Dirty+interval throttling is applied by the caller (the runner): unforced
	/// saves within <c>CheckpointMinIntervalMs</c> of the last write are skipped;
	/// pause/cancel/finalize always force.
	/// </summary>
	public sealed class CheckpointStore : ICheckpointStore
	{
		/// <summary>Checkpoint file extension (never collides with the legacy module's .dlmeta).</summary>
		public const string Extension = ".ftxmeta";

		/// <summary>Temporary file suffix used by the atomic write.</summary>
		public const string TempExtension = ".ftxmeta.tmp";

		private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

		private readonly ICheckpointSerializer serializer;

		private readonly int minIntervalMs;

		private readonly ILogger logger;

		private readonly object sync = new object();

		private readonly Dictionary<string, DateTime> lastWriteUtc =
			new Dictionary<string, DateTime>(StringComparer.Ordinal);

		/// <summary>Creates the store. The logger may be null (logging is skipped then).</summary>
		public CheckpointStore(
			ICheckpointSerializer serializer,
			int minIntervalMs,
			ILogger logger = null)
		{
			this.serializer = serializer
				?? throw new ArgumentNullException(nameof(serializer));

			this.minIntervalMs = minIntervalMs;

			this.logger = logger;
		}

		/// <summary>The checkpoint path for a destination file.</summary>
		public static string GetCheckpointPath(string destinationPath)
		{
			return destinationPath + Extension;
		}

		/// <summary>The temporary path for a checkpoint path.</summary>
		public static string GetTempPath(string checkpointPath)
		{
			return checkpointPath + ".tmp";
		}

		/// <inheritdoc/>
		public bool TrySave(
			string checkpointPath,
			TransferCheckpoint checkpoint,
			bool force = false,
			CancellationToken ct = default)
		{
			if (checkpoint == null)
				throw new ArgumentNullException(nameof(checkpoint));

			if (string.IsNullOrEmpty(checkpointPath))
				throw new ArgumentException("Checkpoint path is null or empty.", nameof(checkpointPath));

			if (checkpoint.Mode == EAcquisitionMode.Stream)
			{
				// Spec §7: Stream jobs never write a checkpoint.
				throw new InvalidOperationException(
					"Stream-mode transfers are never checkpointed (spec §7).");
			}

			lock (sync)
			{
				if (!force && minIntervalMs > 0)
				{
					DateTime lastWrite;

					if (lastWriteUtc.TryGetValue(checkpointPath, out lastWrite))
					{
						double elapsedMs = (DateTime.UtcNow - lastWrite).TotalMilliseconds;

						if (elapsedMs < minIntervalMs)
							return false;
					}
				}

				ct.ThrowIfCancellationRequested();

				checkpoint.UpdatedUtc = DateTimeOffset.UtcNow;

				string text = serializer.Serialize(checkpoint);

				string tempPath = GetTempPath(checkpointPath);

				string directory = System.IO.Path.GetDirectoryName(
					System.IO.Path.GetFullPath(checkpointPath));

				if (!string.IsNullOrEmpty(directory))
					Directory.CreateDirectory(directory);

				// Atomic write: full tmp file, then overwrite the target in one move.
				using (var fileStream = new FileStream(
					tempPath,
					FileMode.Create,
					FileAccess.Write,
					FileShare.None))
				{
					byte[] bytes = Utf8NoBom.GetBytes(text);

					fileStream.Write(bytes, 0, bytes.Length);

					fileStream.Flush(flushToDisk: true);
				}

				ct.ThrowIfCancellationRequested();

				// File.Move(source, destination, overwrite: true) is available in
				// netstandard2.1; Unity's .NET Standard 2.1 profile does not surface
				// the overload on all host runtimes, so delete-then-move is used.
				// The replace is not strictly rename-atomic on the rare runtime
				// without the overload, but the crash window is a single unlink and
				// corrupt-state tolerance on read (TryLoad returns null) covers it.
#if NET5_0_OR_GREATER
				File.Move(tempPath, checkpointPath, overwrite: true);
#else
				if (File.Exists(checkpointPath))
					File.Delete(checkpointPath);

				File.Move(tempPath, checkpointPath);
#endif

				lastWriteUtc[checkpointPath] = DateTime.UtcNow;

				return true;
			}
		}

		/// <inheritdoc/>
		public TransferCheckpoint TryLoad(
			string checkpointPath,
			CancellationToken ct = default)
		{
			if (string.IsNullOrEmpty(checkpointPath))
				throw new ArgumentException("Checkpoint path is null or empty.", nameof(checkpointPath));

			string text;

			try
			{
				if (!File.Exists(checkpointPath))
					return null;

				text = File.ReadAllText(checkpointPath);
			}
			catch (Exception exception)
			{
				logger?.LogWarning(
					$"[FileTransferV2] Could not read checkpoint '{checkpointPath}': " +
					$"{exception.GetType().Name}: {exception.Message}. Skipping it.");

				return null;
			}

			ct.ThrowIfCancellationRequested();

			try
			{
				TransferCheckpoint checkpoint = serializer.Deserialize(text);

				if (checkpoint.Mode == EAcquisitionMode.Stream)
				{
					// Defense in depth (the serializer already rejects this):
					// Stream jobs leave no checkpoint by design.
					logger?.LogWarning(
						$"[FileTransferV2] Checkpoint '{checkpointPath}' is a Stream-mode " +
						"artifact, which is never resumable (spec §7). Skipping it.");

					return null;
				}

				return checkpoint;
			}
			catch (CheckpointVersionException exception)
			{
				logger?.LogWarning(
					$"[FileTransferV2] Checkpoint '{checkpointPath}' has unsupported version " +
					$"{exception.FoundVersion} (expected {exception.ExpectedVersion}). Skipping it.");

				return null;
			}
			catch (CheckpointSerializationException exception)
			{
				logger?.LogWarning(
					$"[FileTransferV2] Checkpoint '{checkpointPath}' is corrupt: " +
					$"{exception.Message} Skipping it.");

				return null;
			}
		}

		/// <inheritdoc/>
		public void Delete(string checkpointPath)
		{
			if (string.IsNullOrEmpty(checkpointPath))
				return;

			lock (sync)
			{
				lastWriteUtc.Remove(checkpointPath);

				try
				{
					if (File.Exists(checkpointPath))
						File.Delete(checkpointPath);
				}
				catch (Exception exception)
				{
					logger?.LogWarning(
						$"[FileTransferV2] Could not delete checkpoint '{checkpointPath}': " +
						$"{exception.GetType().Name}: {exception.Message}.");
				}
			}
		}

		/// <inheritdoc/>
		public IReadOnlyList<PersistedTransferDescriptor> DiscoverPersisted(string directory)
		{
			var result = new List<PersistedTransferDescriptor>();

			if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
				return result;

			string[] files;

			try
			{
				files = Directory.GetFiles(directory, "*" + Extension, SearchOption.TopDirectoryOnly);
			}
			catch (Exception exception)
			{
				logger?.LogWarning(
					$"[FileTransferV2] Could not scan '{directory}' for checkpoints: " +
					$"{exception.GetType().Name}: {exception.Message}.");

				return result;
			}

			foreach (string checkpointPath in files)
			{
				TransferCheckpoint checkpoint = TryLoad(checkpointPath);

				if (checkpoint == null)
					continue;

				long bytesWritten = 0;

				for (int i = 0; i < checkpoint.Chunks.Count; i++)
				{
					CheckpointChunkEntry chunk = checkpoint.Chunks[i];

					if (chunk.Written)
						bytesWritten += chunk.End - chunk.Start + 1;
				}

				float progress = checkpoint.TotalBytes > 0
					? (float)((double)bytesWritten / checkpoint.TotalBytes)
					: -1f;

				result.Add(
					new PersistedTransferDescriptor
					{
						Url = checkpoint.Url,
						DestinationPath = checkpoint.DestinationPath,
						CheckpointPath = checkpointPath,
						Mode = checkpoint.Mode,
						TotalBytes = checkpoint.TotalBytes,
						BytesWritten = bytesWritten,
						Progress = progress
					});
			}

			return result;
		}
	}
}
