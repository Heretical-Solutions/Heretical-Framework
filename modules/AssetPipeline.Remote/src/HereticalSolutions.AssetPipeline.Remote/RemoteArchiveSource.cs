using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.AssetPipeline.Archives;

using HereticalSolutions.Networking.FileTransfer;

namespace HereticalSolutions.AssetPipeline.Remote
{
	/// <summary>
	/// Remote archive source over the file-transfer layer:
	/// URI-form <see cref="ArchiveLocator"/> → resumable download via
	/// <see cref="ITransferClient"/> → verified local cache copy →
	/// <see cref="FileArchive"/> over the cached bytes.
	///
	/// Two-layer integrity:
	/// <list type="number">
	/// <item><b>Transport integrity</b> — the transfer layer verifies the
	/// whole-file checksum of the finished download (SHA-256 recorded by default;
	/// host-pinned via <see cref="RemoteArchiveSettings.ExpectedChecksum"/>); a
	/// mismatch deletes the file and fails the job. Only transport-verified
	/// downloads enter the cache index.</item>
	/// <item><b>Storage integrity</b> — the archive format's own checks at
	/// <see cref="FileArchive"/> open (magic/version, directory bounds, directory
	/// xxHash64) plus per-payload xxHash64 on every read thereafter. A cached
	/// copy that fails these is evicted and refetched.</item>
	/// </list>
	/// The two layers are deliberately independent: transport guards the bytes
	/// on the wire, the archive format guards the bytes at rest.
	///
	/// Cache-first policy: a complete + verified cached copy (matched by URL →
	/// content-addressed cache entry with its transport checksum recorded in the
	/// persisted JSON index) is reused without touching the network. A corrupt,
	/// truncated, missing or expectation-mismatched entry is refetched.
	///
	/// Resume: the transfer layer's checkpoints (<c>.ftxmeta</c>) survive a
	/// disposed client; on a miss this source first asks the client to discover persisted
	/// state for the cache file and resumes it, so a killed download continues
	/// instead of restarting.
	/// </summary>
	public sealed class RemoteArchiveSource : IAssetArchiveSource, IDisposable
	{
		private readonly RemoteArchiveSettings _settings;

		private readonly ITransferClient _client;

		private readonly bool _ownsClient;

		private readonly ArchiveCodecRegistry _codecRegistry;

		private readonly RemoteArchiveCacheStore _cacheStore;

		private bool _disposed;

		/// <summary>
		/// Creates the source over an existing transfer client.
		/// </summary>
		/// <param name="settings">Cache directory + integrity settings. Required.</param>
		/// <param name="client">The transfer client to download with. Required.</param>
		/// <param name="ownsClient">When true, disposing the source disposes the client.</param>
		/// <param name="codecRegistry">
		/// Codec registry for the opened <see cref="FileArchive"/>s; null = default
		/// (None; Lz4 when compiled with LZ4_SUPPORT).
		/// </param>
		public RemoteArchiveSource(
			RemoteArchiveSettings settings,
			ITransferClient client,
			bool ownsClient = false,
			ArchiveCodecRegistry codecRegistry = null)
		{
			if (settings == null)
				throw new ArgumentNullException(nameof(settings));

			if (string.IsNullOrEmpty(settings.CacheDirectory))
				throw new ArgumentException(
					"RemoteArchiveSettings.CacheDirectory is required.", nameof(settings));

			_settings = settings;

			_client = client ?? throw new ArgumentNullException(nameof(client));

			_ownsClient = ownsClient;

			_codecRegistry = codecRegistry ?? ArchiveCodecRegistry.CreateDefault();

			_cacheStore = new RemoteArchiveCacheStore(settings.CacheDirectory);

			TryLoadCacheIndex();
		}

		/// <summary>
		/// Creates a source owning a default <see cref="TransferClient"/> built
		/// from <paramref name="transferSettings"/> (default settings when null).
		/// The client is disposed with the source.
		/// </summary>
		public static RemoteArchiveSource CreateDefault(
			RemoteArchiveSettings settings,
			FileTransferSettings transferSettings = null,
			ArchiveCodecRegistry codecRegistry = null)
		{
			var client = new TransferClient(transferSettings ?? new FileTransferSettings());

			return new RemoteArchiveSource(settings, client, ownsClient: true, codecRegistry);
		}

		/// <inheritdoc/>
		/// <summary>
		/// Synchronous open: blocks on <see cref="OpenAsync"/> completion (tools
		/// usage; hosts that stream should use the async handle).
		/// </summary>
		public IAssetArchive Open(ArchiveLocator locator)
		{
			RemoteArchiveOpenHandle handle = OpenAsyncInternal(locator);

			while (!handle.IsCompleted && !handle.IsCanceled && handle.Error == null)
				Thread.Sleep(1);

			if (handle.IsCanceled)
			{
				handle.Dispose();
				throw new InvalidOperationException("The remote archive open was cancelled.");
			}

			Exception error = handle.Error;

			if (error != null)
			{
				handle.Dispose();
				throw new InvalidOperationException(
					"Remote archive open failed: " + error.Message, error);
			}

			return handle.Result(); // ownership transfers; the handle goes inert
		}

		/// <summary>
		/// Opens the archive asynchronously. The returned handle reports progress
		/// (mirroring transfer snapshot progress), completes with the opened
		/// archive (ownership transfers on <c>Result()</c>), and cancels the
		/// in-flight transfer on <c>Cancel()</c>/<c>Dispose()</c>.
		/// </summary>
		public IAsyncArchiveOpen OpenAsync(ArchiveLocator locator)
		{
			return OpenAsyncInternal(locator);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (_disposed)
				return;

			_disposed = true;

			if (_ownsClient)
				_client.Dispose();
		}

		// ------------------------------------------------------------------
		// Open pipeline
		// ------------------------------------------------------------------

		private RemoteArchiveOpenHandle OpenAsyncInternal(ArchiveLocator locator)
		{
			if (_disposed)
				throw new ObjectDisposedException(nameof(RemoteArchiveSource));

			if (!locator.IsUri)
			{
				throw new ArgumentException(
					"RemoteArchiveSource requires a URI-form locator (ArchiveLocator.FromUri). " +
					"Use FileArchiveSource for local files.");
			}

			var handle = new RemoteArchiveOpenHandle(locator);

			var cancellation = new CancellationTokenSource();

			// Pre-transfer cancel: cancellation must work even before BeginAsync
			// has returned a job id.
			handle.CancelHook = () =>
			{
				try { cancellation.Cancel(); } catch { }
			};

			Task.Run(() => RunOpenAsync(handle, locator, cancellation));

			return handle;
		}

		private async Task RunOpenAsync(
			RemoteArchiveOpenHandle handle,
			ArchiveLocator locator,
			CancellationTokenSource cancellation)
		{
			string url = locator.Uri.ToString();

			string expectedChecksum = RemoteArchiveCacheStore.NormalizeChecksum(
				_settings.ExpectedChecksum);

			string expectedChecksumType = expectedChecksum != null
				? _settings.ExpectedChecksumType.ToString()
				: null;

			try
			{
				// ---- cache-first ----

				string localPath = _cacheStore.TryGetVerifiedLocalCopy(
					url, expectedChecksum, expectedChecksumType);

				if (localPath != null && TryOpenLocal(localPath, url, out FileArchive cachedArchive))
				{
					handle.Complete(cachedArchive);
					return;
				}

				// ---- download (resume-aware) ----

				localPath = _cacheStore.GetLocalPath(url);

				string localFileName = RemoteArchiveCacheStore.ComputeLocalFileName(url);

				Directory.CreateDirectory(_settings.CacheDirectory);

				string jobId = await BeginOrResumeAsync(
					url,
					localPath,
					expectedChecksum,
					cancellation.Token).ConfigureAwait(false);

				// Now that the job exists, cancel can also reach the client.
				handle.CancelHook = () =>
				{
					try { cancellation.Cancel(); } catch { }
					try { _ = _client.CancelAsync(jobId); } catch { }
				};

				TransferSnapshot terminal = await AwaitTerminalAsync(
					jobId, handle, cancellation.Token).ConfigureAwait(false);

				if (handle.IsCanceled)
					return; // cancel semantics already applied

				if (terminal.Status == ETransferStatus.Cancelled)
				{
					throw new InvalidOperationException(
						"Transfer of '" + url + "' was cancelled externally.");
				}

				if (terminal.Status != ETransferStatus.Completed)
				{
					throw new InvalidOperationException(
						"Transfer of '" + url + "' failed: "
						+ (terminal.Error ?? terminal.Status.ToString()));
				}

				// Transport integrity was verified by the transfer layer when an
				// expectation was pinned; for trust-on-first-use we record the
				// SHA-256 of the verified-on-disk bytes ourselves.
				string contentChecksum = expectedChecksum != null
					? expectedChecksum
					: RemoteArchiveCacheStore.ComputeFileSha256Hex(localPath);

				string checksumType = expectedChecksum != null
					? expectedChecksumType
					: EChecksumType.Sha256.ToString();

				long totalBytes = terminal.TotalBytes >= 0
					? terminal.TotalBytes
					: new FileInfo(localPath).Length;

				_cacheStore.RecordCompleted(
					url,
					localFileName,
					totalBytes,
					contentChecksum,
					checksumType,
					expectedChecksum,
					expectedChecksumType);

				// ---- archive-layer integrity over fresh bytes ----
				// A structurally invalid (but transport-intact) download faults:
				// refetching identical bytes would loop forever.
				FileArchive archive;

				try
				{
					archive = new FileArchive(
						ArchiveLocator.FromFile(localPath),
						_codecRegistry);
				}
				catch (ArchiveFormatException exception)
				{
					_cacheStore.Invalidate(url);

					throw new InvalidOperationException(
						"The downloaded archive '" + url
						+ "' failed the archive format's own integrity checks.", exception);
				}

				handle.Complete(archive);
			}
			catch (OperationCanceledException exception)
			{
				if (!handle.IsCanceled)
					handle.Fault(exception);
			}
			catch (Exception exception)
			{
				handle.Fault(exception);
			}

			// Terminal-state guarantee: the handle must never be left pending
			// (e.g. an externally disposed client aborting the job).
			if (!handle.IsCompleted && !handle.IsCanceled && handle.Error == null)
			{
				handle.Fault(new InvalidOperationException(
					"Remote archive open ended without a terminal result."));
			}
		}

		private async Task<string> BeginOrResumeAsync(
			string url,
			string localPath,
			string expectedChecksum,
			CancellationToken cancellationToken)
		{
			// Resume a checkpointed partial download from a previous session
			// (the transfer layer flushes checkpoints on pause/cancel/shutdown).
			try
			{
				IReadOnlyList<PersistedTransferDescriptor> persisted =
					_client.DiscoverPersisted(_settings.CacheDirectory);

				for (int i = 0; i < persisted.Count; i++)
				{
					PersistedTransferDescriptor descriptor = persisted[i];

					if (!string.Equals(
						descriptor.DestinationPath, localPath, StringComparison.Ordinal))
					{
						continue;
					}

					try
					{
						descriptor.Url = url; // the URL may have moved (port/host)

						return await _client.ResumePersistedAsync(
							descriptor, cancellationToken).ConfigureAwait(false);
					}
					catch
					{
						// Restore inconsistency: fall through to a fresh transfer.
					}
				}
			}
			catch
			{
				// Discovery is best effort; a fresh transfer always works.
			}

			var request = new TransferRequest
			{
				Url = url,
				DestinationPath = localPath,
				ExpectedChecksum = expectedChecksum,
				ChecksumType = expectedChecksum != null
					? _settings.ExpectedChecksumType
					: EChecksumType.None
			};

			return await _client.BeginAsync(request, cancellationToken).ConfigureAwait(false);
		}

		private async Task<TransferSnapshot> AwaitTerminalAsync(
			string jobId,
			RemoteArchiveOpenHandle handle,
			CancellationToken cancellationToken)
		{
			while (true)
			{
				cancellationToken.ThrowIfCancellationRequested();

				TransferSnapshot snapshot = _client.GetSnapshot(jobId);

				if (snapshot != null)
				{
					handle.SetProgress(snapshot.Progress);

					if (snapshot.Status == ETransferStatus.Completed
						|| snapshot.Status == ETransferStatus.Failed
						|| snapshot.Status == ETransferStatus.Cancelled)
					{
						return snapshot;
					}
				}

				try
				{
					await Task.Delay(_settings.ProgressPollIntervalMs, cancellationToken)
						.ConfigureAwait(false);
				}
				catch (OperationCanceledException)
				{
					cancellationToken.ThrowIfCancellationRequested();
					throw;
				}
			}
		}

		/// <summary>
		/// Opens the cached copy through the archive layer's own integrity
		/// checks. Any failure there (structural corruption, directory checksum
		/// mismatch, I/O race) evicts the entry — corrupt cache = refetch.
		/// </summary>
		private bool TryOpenLocal(string localPath, string url, out FileArchive archive)
		{
			archive = null;

			try
			{
				archive = new FileArchive(
					ArchiveLocator.FromFile(localPath),
					_codecRegistry);

				return true;
			}
			catch (Exception)
			{
				// Not reusable: drop the entry (and the file) and refetch.
				_cacheStore.Invalidate(url);

				return false;
			}
		}

		private void TryLoadCacheIndex()
		{
			try
			{
				_cacheStore.Load();
			}
			catch (RemoteCacheIndexException)
			{
				// Malformed index: quarantined by the store; the cache starts empty.
			}
		}
	}
}
