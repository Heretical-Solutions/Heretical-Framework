using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// The transfer actor (spec §4.1, §5). One long-lived runner task per job
	/// owns ALL mutable job state; control operations enqueue commands into the
	/// runner's inbox instead of reaching into job state. A single
	/// <see cref="CancellationTokenSource"/> per job is owned and disposed by
	/// the runner after it has drained (no dispose-while-in-flight hazard).
	///
	/// Runner responsibilities:
	/// - state machine per spec §5 — transitions happen ONLY here, each one
	///   publishes a snapshot
	/// - command drain at defined checkpoints: before dispatching a chunk,
	///   between pipeline steps, and after each chunk completion
	/// - pause per D4 (abort-on-pause): the pause cancels a fetch-loop-scoped
	///   token, partial chunks are discarded and never checkpointed (a chunk
	///   flips to Written only after its storage write completes), resume
	///   re-fetches the aborted ranges
	/// - escalation switch (mid-download 200): truncate storage, restart as
	///   Stream from offset 0, exactly once per job (spec §4.2; a second
	///   escalation in a Stream job fails instead of looping)
	/// - checkpoint writes: throttled while dirty, forced on pause/finalize;
	///   deleted on Completed/Cancelled(delete); Stream never checkpoints (§7)
	/// - snapshot publishes: 250 ms tick throttle + every transition (§4.7)
	///
	/// Pipeline passes live in <c>TransferJobRunner.Pipelines.cs</c>; resume
	/// seeding lives in <c>TransferJobRunner.Resume.cs</c>.
	/// </summary>
	public sealed partial class TransferJobRunner
	{
		/// <summary>Runner tick interval; also the SpeedMeter tick (spec §4.6).</summary>
		public static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(250);

		/// <summary>Classification of one drained command.</summary>
		public enum ECommandEffect
		{
			/// <summary>No command pending.</summary>
			None,

			/// <summary>No effect (illegal in the current state or duplicate).</summary>
			NoOp,

			/// <summary>Pause applied — abort the fetch loop now.</summary>
			Pause,

			/// <summary>Resume applied — re-enter the pipeline.</summary>
			Resume,

			/// <summary>Cancel applied — abort everything now.</summary>
			Cancel
		}

		/// <summary>A control command plus its acknowledgment.</summary>
		public sealed class Command
		{
			/// <summary>PauseRequested / ResumeRequested / CancelRequested.</summary>
			public ETransferCommand Kind;

			/// <summary>Cancel only: delete the partial file (spec §5).</summary>
			public bool DeletePartialFile = true;

			/// <summary>
			/// Completed by the runner when the command has been applied (or
			/// deemed a no-op). The result is true when the command took effect.
			/// </summary>
			public readonly TaskCompletionSource<bool> Ack =
				new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		}

		private readonly string jobId;

		private readonly TransferRequest request;

		private readonly FileTransferSettings settings;

		private readonly BufferPool bufferPool;

		private readonly ICheckpointStore checkpointStore;

		private readonly ILogger logger;

		// Testability seam: replaces the scheduler's backoff-delay computation
		// (tests assert the spec policy on TransferErrorClassifier separately).
		private readonly Func<int, TimeSpan> backoffOverride;

		private readonly ConcurrentQueue<Command> inbox = new ConcurrentQueue<Command>();

		// Guards the enqueue-vs-teardown race: once the runner's final inbox
		// sweep ran, no command may enter the queue un-drained (its Ack would
		// never complete, hanging PauseAsync/ResumeAsync/CancelAsync callers
		// on already-terminal jobs).
		private readonly object inboxSync = new object();

		private bool terminated;

		private readonly SpeedMeter speedMeter = new SpeedMeter();

		private readonly SnapshotPublisher publisher;

		// Set by AbortForShutdown (client Dispose, R10): the job CTS is cancelled
		// as soon as the client shuts down.
		private volatile bool disposeOnCompletion;

		// ------------------------------------------------------------------
		// Runner-owned mutable job state (touched on the runner thread only)
		// ------------------------------------------------------------------

		private ETransferStatus status;

		private EAcquisitionMode mode;

		private long totalBytes = -1;

		private string resolvedUrl;

		private string eTag;

		private DateTimeOffset? lastModified;

		private string error;

		private bool escalatedToStream;

		private bool discoveryComplete;

		private bool checkpointDirty;

		private DateTimeOffset createdUtc;

		private System.Collections.Generic.List<ChunkRange> chunks;

		private CancellationTokenSource jobCts;

		// Swapped by the runner at pause/resume boundaries; read by the fetch
		// delegates. Linked to jobCts while downloading; cancelled on pause (D4).
		private CancellationToken fetchToken;

		private CancellationTokenSource fetchCts;

		private CancellationTokenSource commandSignalCts;

		private ITransferStorage storage;

		// Byte counter: bumped by the fetch delegates via Interlocked (spec
		// §4.1), read by the runner for snapshots/speed/finalize. It is a
		// swappable pass-scoped counter (a new one per pipeline pass): swapping
		// discards the previous generation, so a Progress<T>.Report callback
		// still queued from an aborted/cancelled sibling fetch updates a dead
		// counter instead of inflating the live one. The resume seed counts
		// the checkpointed written bytes directly into the current counter.
		private ByteCounter bytesReceived = new ByteCounter();

		// S8 resume seeding (see TransferJobRunner.Resume.cs).
		private bool resumedFromCheckpoint;

		private long checkpointFrontierOffset = -1;

		/// <summary>Creates a runner for a fresh job.</summary>
		public TransferJobRunner(
			string jobId,
			TransferRequest request,
			FileTransferSettings settings,
			BufferPool bufferPool,
			ICheckpointStore checkpointStore,
			SnapshotPublisher publisher,
			ILogger logger = null,
			Func<int, TimeSpan> backoffOverride = null)
		{
			this.jobId = jobId ?? throw new ArgumentNullException(nameof(jobId));

			this.request = request ?? throw new ArgumentNullException(nameof(request));

			this.settings = settings ?? throw new ArgumentNullException(nameof(settings));

			this.bufferPool = bufferPool;

			this.checkpointStore = checkpointStore;

			this.publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));

			this.logger = logger;

			this.backoffOverride = backoffOverride;

			status = ETransferStatus.Queued;

			mode = EAcquisitionMode.KnownSize; // replaced by the probe
		}

		/// <summary>Job id assigned by the client.</summary>
		public string JobId
		{
			get { return jobId; }
		}

		/// <summary>Destination file path.</summary>
		public string DestinationPath
		{
			get { return request.DestinationPath; }
		}

		/// <summary>The job's snapshot publisher (the client subscribes here).</summary>
		public SnapshotPublisher Publisher
		{
			get { return publisher; }
		}

		// ------------------------------------------------------------------
		// Command entry points (any thread)
		// ------------------------------------------------------------------

		/// <summary>
		/// Enqueues a command and returns a task that completes once the runner
		/// has applied it (or deemed it a no-op). Never blocks the caller.
		/// </summary>
		public Task<bool> EnqueueCommandAsync(
			ETransferCommand kind,
			bool deletePartialFile = true)
		{
			var command = new Command
			{
				Kind = kind,
				DeletePartialFile = deletePartialFile
			};

			lock (inboxSync)
			{
				if (terminated)
				{
					// The runner is gone and its final inbox sweep already ran:
					// nothing would ever drain this command, so the Ack would
					// never complete. Answer immediately as a no-op instead.
					return Task.FromResult(false);
				}

				inbox.Enqueue(command);
			}

			// Wake the runner immediately (cancel latency is immediate, §5).
			CancellationTokenSource signal = Volatile.Read(ref commandSignalCts);

			if (signal != null)
			{
				try
				{
					signal.Cancel();
				}
				catch (ObjectDisposedException)
				{
					// Runner already tore the signal down; the command is
					// drained in the final inbox sweep.
				}
			}

			return command.Ack.Task;
		}

		/// <summary>
		/// Cancels the job CTS without a command (client shutdown, R10). The
		/// runner flushes the checkpoint on its way out, so a process/editor
		/// restart can resume from it (S8).
		/// </summary>
		public void AbortForShutdown()
		{
			disposeOnCompletion = true;

			try
			{
				jobCts?.Cancel();

				Volatile.Read(ref commandSignalCts)?.Cancel();
			}
			catch (ObjectDisposedException)
			{
			}
		}

		// ------------------------------------------------------------------
		// The actor loop
		// ------------------------------------------------------------------

		/// <summary>
		/// Runs the job to a terminal state. Exactly one call per job. Never
		/// throws — every failure lands in <c>error</c> and the Failed status
		/// (spec §8: all failures publish a final snapshot).
		/// </summary>
		public async Task RunAsync(IProtocolHandler handler)
		{
			jobCts = new CancellationTokenSource();

			fetchCts = CancellationTokenSource.CreateLinkedTokenSource(jobCts.Token);

			fetchToken = fetchCts.Token;

			commandSignalCts = CancellationTokenSource.CreateLinkedTokenSource(jobCts.Token);

			IProtocolHandler ownedHandler = null;

			try
			{
				// Per-request headers require a dedicated handler instance
				// (the shared registry handler is stateless across jobs).
				if (request.Headers != null && handler is HttpProtocolHandler)
				{
					ownedHandler = new HttpProtocolHandler(
						settings,
						bufferPool,
						request.Headers,
						logger);

					handler = ownedHandler;
				}

				TransitionTo(ETransferStatus.Probing);

				if (resumedFromCheckpoint)
				{
					if (!TrySeedFromCheckpoint())
						return; // EnterFailed already ran
				}
				else
				{
					if (!await ProbeAndOpen(handler).ConfigureAwait(false))
						return; // transition already published
				}

				// BeginAsync returns once the job is Downloading (spec §3).
				TransitionTo(ETransferStatus.Downloading);

				// Main actor loop: pipeline passes until completion, cancel,
				// failure, or the mid-download escalation; pause parks the
				// runner (the pass discarded in-flight fetches per D4).
				while (true)
				{
					ChunkedPassOutcome outcome = mode == EAcquisitionMode.Stream
						? await RunStreamPass(handler).ConfigureAwait(false)
						: await RunChunkedPass(handler).ConfigureAwait(false);

					switch (outcome.Exit)
					{
						case EChunkedPassExit.Completed:
						{
							await FinalizeAsync().ConfigureAwait(false);

							return;
						}

						case EChunkedPassExit.Paused:
						{
							// Park until Resume or Cancel (status: Paused).
							// fetchToken is stale (its CTS was cancelled by the
							// pause); RenewFetchToken after Resume. The park
							// delay observes jobCts: AbortForShutdown (client
							// dispose, R10) cancels it, unwinding the runner
							// into the finally — where the checkpoint is
							// flushed and the storage released — instead of
							// leaving the destination handle (and its buffered
							// bytes) parked forever.
							try
							{
								while (true)
								{
									ECommandEffect parkedCommand =
										DrainCommands(out bool parkedDeletePartialFile);

									if (parkedCommand == ECommandEffect.Cancel)
									{
										EnterCancelled(parkedDeletePartialFile);

										return;
									}

									if (parkedCommand == ECommandEffect.Resume)
									{
										RenewFetchToken();

										break;
									}

									await Task.Delay(TickInterval, jobCts.Token).ConfigureAwait(false);
								}
							}
							catch (OperationCanceledException)
							{
								// Job-level abort while parked: fall through to
								// the finally (checkpoint flush happens there).
								return;
							}

							continue;
						}

						case EChunkedPassExit.Cancelled:
						{
							EnterCancelled(outcome.CancelDeletePartialFile);

							return;
						}

						case EChunkedPassExit.Failed:
							return; // EnterFailed already ran inside the pass

						case EChunkedPassExit.Aborted:
							// Client shutdown without a Cancel command (R10):
							// unwind — the finally flushes the checkpoint so a
							// restart can resume (S8).
							return;

						case EChunkedPassExit.Escalate:
						{
							if (escalatedToStream)
							{
								// Double-switch is impossible: a Stream job
								// that somehow escalates again fails instead
								// of looping (S6 exit criteria).
								EnterFailed(
									"Server returned 200 to a ranged request twice; " +
									"cannot escalate again.");

								return;
							}

						// Mid-download 200 switch (spec §4.2): cancel
						// siblings, truncate storage and restart in-place
						// as Stream from offset 0 — a pipeline transition
						// inside the runner, not a re-entrant outer-loop
						// flag. The switch is preceded by the sibling drain
						// (RunChunkedPass already observed every in-flight
						// fetch end), so no delegate touches storage after
						// the truncate; the counter swap below additionally
						// orphans any Progress<T>.Report callback still
						// queued by a cancelled sibling (the callback would
						// otherwise inflate TotalBytes at Stream finalize
						// and TrimTo would zero-extend the file past EOF).
						escalatedToStream = true;

						mode = EAcquisitionMode.Stream;

						chunks = null;

						bytesReceived = new ByteCounter();

							speedMeter.Reset();

							storage.TrimTo(0);

							logger?.Log(
								$"[FileTransferV2] Job {jobId}: switching to the " +
								"Stream pipeline (server ignored Range mid-download).");

							continue;
						}
					}
				}
			}
			finally
			{
				// Client shutdown (R10): cancel aborts immediately, but the
				// checkpoint is kept so a restart can resume from it (S8). The
				// flush must land BEFORE the checkpoint write: a checkpointed
				// chunk's bytes must already be durable, or the resumed job
				// would trust and skip ranges that never reached the disk.
				if (disposeOnCompletion && status != ETransferStatus.Completed)
				{
					try
					{
						storage?.HardFlush();

						SaveCheckpoint(force: true);
					}
					catch
					{
					}
				}

				// The runner owns the storage it opened (probe / checkpoint
				// seed); release the stream on every exit so a paused job's
				// buffered bytes are never stranded in a leaked handle after
				// the client is disposed (a later process must see the same
				// bytes and length the checkpoint claims).
				TryDisposeStorage();

				// Single CTS owned + disposed by the runner after the drain
				// (spec §4.1).
				DrainInboxAsNoOp();

				fetchCts?.Dispose();

				commandSignalCts?.Dispose();

				jobCts?.Dispose();

				ownedHandler?.Dispose();
			}
		}

		/// <summary>
		/// Creates a fresh fetch-loop token linked to the single job CTS (no
		/// dual-CTS plane, spec §4.1) and renews the command wake signal.
		/// Called by the runner after a Resume.
		/// </summary>
		private void RenewFetchToken()
		{
			fetchCts?.Dispose();

			fetchCts = CancellationTokenSource.CreateLinkedTokenSource(jobCts.Token);

			fetchToken = fetchCts.Token;
		}

		// ------------------------------------------------------------------
		// Probe + open (fresh jobs)
		// ------------------------------------------------------------------

		private async Task<bool> ProbeAndOpen(IProtocolHandler handler)
		{
			ProbeResult probe;

			try
			{
				probe = await handler
					.ProbeAsync(new Uri(request.Url), settings.ChunkSizeBytes, jobCts.Token)
					.ConfigureAwait(false);
			}
			catch (OperationCanceledException)
			{
				TransitionTo(ETransferStatus.Cancelled);

				return false;
			}
			catch (Exception exception)
			{
				// Fatal probe error: BeginAsync throws (the client unwraps the
				// runner's snapshot error into the returned task — spec §3).
				EnterFailed($"Probe failed: {exception.Message}");

				return false;
			}

			mode = probe.Mode;

			totalBytes = probe.TotalBytes;

			resolvedUrl = probe.ResolvedUrl;

			eTag = probe.ETag;

			lastModified = probe.LastModified;

			if (mode == EAcquisitionMode.Stream && !request.AllowStreamFallback)
			{
				EnterFailed(
					"Server does not support ranged requests and " +
					"AllowStreamFallback is false.");

				return false;
			}

			storage = new PositionalFileStorage(logger);

			try
			{
				storage.Open(
					request.DestinationPath,
					mode == EAcquisitionMode.KnownSize ? totalBytes : -1);
			}
			catch (Exception exception)
			{
				// Destination I/O errors are fatal (spec §8).
				EnterFailed($"Could not open destination: {exception.Message}");

				return false;
			}

			createdUtc = DateTimeOffset.UtcNow;

			InitializeChunkMap();

			return true;
		}

		private void InitializeChunkMap()
		{
			if (mode == EAcquisitionMode.Stream)
			{
				chunks = null;

				return;
			}

			chunks = new System.Collections.Generic.List<ChunkRange>();

			if (mode == EAcquisitionMode.KnownSize)
			{
				long chunkSize = settings.ChunkSizeBytes;

				for (long start = 0; start < totalBytes; start += chunkSize)
				{
					long end = Math.Min(start + chunkSize - 1, totalBytes - 1);

					chunks.Add(new ChunkRange(start, end));
				}
			}

			// RangeDiscovery starts with an empty map; the frontier appends
			// speculative chunks as the window advances (spec §4.2).
		}

		// ------------------------------------------------------------------
		// Transitions, finalize, checkpoints (runner thread only)
		// ------------------------------------------------------------------

		private void TransitionTo(ETransferStatus next)
		{
			status = next;

			PublishSnapshot(isTransition: true);
		}

		private void EnterFailed(string message)
		{
			error = message;

			// Failed jobs keep checkpoint + partial data (spec §5).
			SaveCheckpoint(force: true);

			TransitionTo(ETransferStatus.Failed);
		}

		private async Task FinalizeAsync()
		{
			TransitionTo(ETransferStatus.Finalizing);

			if (mode == EAcquisitionMode.Stream)
			{
				// TotalBytes is learned from the bytes written (spec §4.2).
				totalBytes = bytesReceived.Value;
			}

			// Trim to the final size: RangeDiscovery files carry a speculative
			// tail (grow-as-written overshoot); KnownSize files were
			// pre-allocated exactly, so this is a no-op for them.
			if (totalBytes >= 0)
				storage.TrimTo(totalBytes);

			SaveCheckpoint(force: true);

			// Flush before the checkpoint marker disappears so the file on disk
			// is complete first.
			storage.HardFlush();

			DeleteCheckpoint();

			string checksum = request.ExpectedChecksum;

			EChecksumType checksumType = request.ChecksumType;

			if (checksumType != EChecksumType.None && !string.IsNullOrEmpty(checksum))
			{
				TransitionTo(ETransferStatus.Verifying);

				bool matches;

				try
				{
					matches = await ChecksumVerifier
						.VerifyFileAsync(
							request.DestinationPath,
							checksumType,
							checksum,
							jobCts.Token)
						.ConfigureAwait(false);
				}
				catch (OperationCanceledException)
				{
					matches = false;
				}
				catch (Exception exception)
				{
					EnterFailed($"Checksum verification failed: {exception.Message}");

					return;
				}

				if (!matches)
				{
					// Checksum mismatch: delete the file, job → Failed (§8).
					TryDeleteFile();

					EnterFailed($"Checksum mismatch ({checksumType}): expected {checksum}.");

					return;
				}
			}

			TransitionTo(ETransferStatus.Completed);
		}

		/// <summary>
		/// Terminal cancel path (entered from the pipeline passes when a Cancel
		/// command drained). Deletes partial data per the command flag (§5);
		/// otherwise flushes the checkpoint so the partial is resumable.
		/// </summary>
		private void EnterCancelled(bool deletePartialFile)
		{
			if (deletePartialFile)
			{
				DeleteCheckpoint();

				try
				{
					storage?.Dispose();
				}
				catch
				{
				}

				TryDeleteFile();
			}
			else
			{
				SaveCheckpoint(force: true);

				try
				{
					storage?.HardFlush();
				}
				catch
				{
				}
			}

			TransitionTo(ETransferStatus.Cancelled);
		}

		// ------------------------------------------------------------------
		// Commands (drained on the runner thread)
		// ------------------------------------------------------------------

		/// <summary>
		/// Drains the inbox and applies the first effective command. Called by
		/// the pipelines at the defined checkpoints (§4.1): before dispatching a
		/// chunk, between pipeline steps, and after each chunk completion.
		/// <paramref name="cancelDeletePartialFile"/> carries the flag of the
		/// applied Cancel command. Resets the command wake signal for the next
		/// enqueue.
		/// </summary>
		private ECommandEffect DrainCommands(out bool cancelDeletePartialFile)
		{
			cancelDeletePartialFile = true;

			ECommandEffect effect = ECommandEffect.None;

			while (inbox.TryDequeue(out Command command))
			{
				ECommandEffect applied = ApplyCommand(command);

				if (applied != ECommandEffect.NoOp && effect == ECommandEffect.None)
				{
					effect = applied;

					if (applied == ECommandEffect.Cancel)
						cancelDeletePartialFile = command.DeletePartialFile;
				}

				command.Ack.TrySetResult(applied != ECommandEffect.NoOp);
			}

			// Reset the wake signal: enqueues cancel the CURRENT signal, so a
			// fresh one must be in place before the runner waits again. (A
			// command racing the reset is still picked up within one tick —
			// the tick delay is the bounded fallback wake.)
			RenewCommandSignal();

			return effect;
		}

		private ECommandEffect ApplyCommand(Command command)
		{
			switch (command.Kind)
			{
				case ETransferCommand.PauseRequested:
				{
					if (status != ETransferStatus.Downloading)
						return ECommandEffect.NoOp;

					// D4 abort-on-pause: cancel the fetch-loop token; partial
					// chunks are discarded (a chunk flips to Written only after
					// its storage write completes — R11). The forced checkpoint
					// is written by the pipeline pass AFTER the aborted fetches
					// have drained (RunChunkedPass) — saving here would record
					// in-flight chunks whose storage writes the drain is about
					// to discard as written, and resume would then trust and
					// skip ranges that never fully landed on disk.
					try
					{
						fetchCts?.Cancel();
					}
					catch (ObjectDisposedException)
					{
					}

					speedMeter.Reset();

					TransitionTo(ETransferStatus.Paused);

					return ECommandEffect.Pause;
				}

				case ETransferCommand.ResumeRequested:
				{
					if (status != ETransferStatus.Paused)
						return ECommandEffect.NoOp;

					// The fetch-loop token is renewed by the parking loop
					// (RenewFetchToken) after the Resume transition.
					speedMeter.Reset();

					TransitionTo(ETransferStatus.Downloading);

					return ECommandEffect.Resume;
				}

				case ETransferCommand.CancelRequested:
				{
					if (status == ETransferStatus.Completed
						|| status == ETransferStatus.Failed
						|| status == ETransferStatus.Cancelled)
					{
						return ECommandEffect.NoOp;
					}

					return ECommandEffect.Cancel;
				}
			}

			return ECommandEffect.NoOp;
		}

		private void DrainInboxAsNoOp()
		{
			lock (inboxSync)
			{
				// From this point on, EnqueueCommandAsync short-circuits to a
				// false ack instead of orphaning commands in the queue.
				terminated = true;

				while (inbox.TryDequeue(out Command command))
					command.Ack.TrySetResult(false);
			}
		}

		/// <summary>
		/// Replaces the command wake signal with a fresh one linked to the job
		/// CTS (the old one is cancelled and disposed). Runner thread only.
		/// </summary>
		private void RenewCommandSignal()
		{
			CancellationTokenSource oldSignal = commandSignalCts;

			commandSignalCts = CancellationTokenSource.CreateLinkedTokenSource(jobCts.Token);

			oldSignal?.Dispose();
		}

		// ------------------------------------------------------------------
		// Snapshots + checkpoint helpers (runner thread only)
		// ------------------------------------------------------------------

		private void PublishSnapshot(bool isTransition)
		{
			long downloaded = bytesReceived.Value;

			EChunkState[] map = null;

			int written = 0;

			if (chunks != null)
			{
				map = new EChunkState[chunks.Count];

				for (int i = 0; i < chunks.Count; i++)
				{
					map[i] = chunks[i].State;

					if (chunks[i].State == EChunkState.Written)
						written++;
				}
			}

			float progress;

			if (totalBytes > 0)
			{
				progress = (float)Math.Min(1d, (double)downloaded / totalBytes);
			}
			else if (totalBytes == 0)
			{
				progress = status == ETransferStatus.Completed ? 1f : 0f;
			}
			else
			{
				progress = -1f; // indeterminate
			}

			publisher.Publish(
				new TransferSnapshot(
					jobId,
					request.Url,
					request.DestinationPath,
					status,
					mode,
					totalBytes,
					downloaded,
					progress,
					speedMeter.BytesPerSecond,
					map?.Length ?? 0,
					written,
					map,
					mode != EAcquisitionMode.Stream,
					error),
				isTransition);
		}

		private void TickSpeedMeter()
		{
			speedMeter.Tick(bytesReceived.Value);

			PublishSnapshot(isTransition: false);
		}

		/// <summary>
		/// Disposes the storage the runner opened (probe / checkpoint seed),
		/// flushing its buffered bytes. Terminal paths may already have
		/// disposed it (cancel-with-delete); the null-out makes this safe to
		/// run unconditionally.
		/// </summary>
		private void TryDisposeStorage()
		{
			try
			{
				storage?.Dispose();
			}
			catch (Exception exception)
			{
				logger?.LogWarning(
					$"[FileTransferV2] Job {jobId}: could not dispose the storage: " +
					$"{exception.GetType().Name}: {exception.Message}.");
			}

			storage = null;
		}

		private void SaveCheckpoint(bool force)
		{
			if (!settings.WriteCheckpoints)
				return;

			if (mode == EAcquisitionMode.Stream)
				return; // Stream jobs never write a checkpoint (spec §7)

			if (checkpointStore == null)
				return;

			if (!force && !checkpointDirty)
				return;

			var checkpoint = new TransferCheckpoint
			{
				Url = request.Url,
				ResolvedUrl = resolvedUrl,
				DestinationPath = request.DestinationPath,
				Mode = mode,
				TotalBytes = totalBytes,
				DiscoveryComplete = discoveryComplete,
				ExpectedChecksum = request.ExpectedChecksum,
				ChecksumType = request.ChecksumType,
				CreatedUtc = createdUtc
			};

			if (chunks != null)
			{
				for (int i = 0; i < chunks.Count; i++)
				{
					ChunkRange chunk = chunks[i];

					checkpoint.Chunks.Add(
						new CheckpointChunkEntry(
							chunk.Start,
							chunk.End,
							chunk.State == EChunkState.Written));
				}
			}

			try
			{
				if (checkpointStore.TrySave(
					CheckpointStore.GetCheckpointPath(request.DestinationPath),
					checkpoint,
					force))
				{
					checkpointDirty = false;
				}
			}
			catch (Exception exception)
			{
				// Checkpoint I/O must never fail the job (§7 tolerance).
				logger?.LogWarning(
					$"[FileTransferV2] Job {jobId}: checkpoint write failed: " +
					$"{exception.GetType().Name}: {exception.Message}.");
			}
		}

		private void DeleteCheckpoint()
		{
			if (checkpointStore == null || !settings.WriteCheckpoints)
				return;

			checkpointStore.Delete(
				CheckpointStore.GetCheckpointPath(request.DestinationPath));
		}

		private void TryDeleteFile()
		{
			try
			{
				string path = request.DestinationPath;

				if (File.Exists(path))
					File.Delete(path);
			}
			catch (Exception exception)
			{
				logger?.LogWarning(
					$"[FileTransferV2] Job {jobId}: could not delete partial file: " +
					$"{exception.GetType().Name}: {exception.Message}.");
			}
		}

	// ------------------------------------------------------------------
	// Chunk map record (runner-owned; never leaves the runner)
	// ------------------------------------------------------------------

	/// <summary>
	/// Mutable holder for the pass-scoped byte counter (Interlocked-updated
	/// by the fetch delegates). The runner swaps the instance between
	/// pipeline passes (escalation / pause-resume); delegates dispatched
	/// before the swap captured the old instance, so their still-queued
	/// Progress&lt;T&gt;.Report callbacks bump a discarded generation instead
	/// of the live counter.
	/// </summary>
	private sealed class ByteCounter
	{
		private long value;

		/// <summary>Current byte count (thread-safe read).</summary>
		public long Value
		{
			get { return Interlocked.Read(ref value); }
		}

		/// <summary>Adds <paramref name="n"/> bytes (thread-safe).</summary>
		public void Add(long n)
		{
			Interlocked.Add(ref value, n);
		}

		/// <summary>Sets the count (resume seeding; runner thread only).</summary>
		public void Set(long n)
		{
			Interlocked.Exchange(ref value, n);
		}
	}

	private sealed class ChunkRange
		{
			public ChunkRange(long start, long end)
			{
				Start = start;

				End = end;
			}

			public long Start { get; }

			public long End { get; private set; }

			public EChunkState State { get; set; }

			// Recorded by the fetch delegate (sole writer while the chunk is
			// InFlight), read by the runner after the completion is dequeued
			// (happens-before via the completion queue).
			public ERangeFetchOutcome LastOutcome;

			public long LastFinalEnd;

			/// <summary>
			/// RangeDiscovery terminator: shrinks a short-read chunk to the bytes
			/// that actually arrived (spec §4.2 overshoot handling).
			/// </summary>
			public void ShrinkTo(long newEnd)
			{
				End = newEnd;
			}
		}
	}

	/// <summary>Control commands accepted by a job runner's inbox (spec §4.1).</summary>
	public enum ETransferCommand
	{
		/// <summary>Abort in-flight fetches and park the job (D4 abort-on-pause).</summary>
		PauseRequested,

		/// <summary>Re-enter the pipeline for a paused job.</summary>
		ResumeRequested,

		/// <summary>Abort everything immediately; delete partial per flag.</summary>
		CancelRequested
	}
}
