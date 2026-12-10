using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Public entry point of the file transfer module (spec §3, §4).
	///
	/// Owns the protocol-handler registry (http+https built in), the
	/// duplicate-destination guard, and one <see cref="TransferJobRunner"/>
	/// actor per job. No mutable job objects escape the client: consumers
	/// observe jobs exclusively through immutable <see cref="TransferSnapshot"/>s.
	///
	/// Thread-safe: all methods may be called from any thread. Snapshot events
	/// are raised on thread-pool threads (marshalling is the consumer's
	/// responsibility, documented on <see cref="SnapshotChanged"/>).
	/// </summary>
	public sealed class TransferClient : ITransferClient
	{
		private readonly object sync = new object();

		private readonly Dictionary<string, JobHandle> jobsById =
			new Dictionary<string, JobHandle>(StringComparer.Ordinal);

		private readonly Dictionary<string, string> activeDestinations =
			new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		private readonly List<IProtocolHandler> handlers = new List<IProtocolHandler>();

		private readonly FileTransferSettings settings;

		private readonly BufferPool bufferPool;

		private readonly ICheckpointStore checkpointStore;

		private readonly ILogger logger;

		private readonly bool ownsHandlers;

		// Testability seam: zero-delay retry backoff for tests (the spec policy
		// itself is asserted against TransferErrorClassifier).
		private readonly Func<int, TimeSpan> backoffOverride;

		private bool disposed;

		/// <summary>
		/// Creates a client with the built-in HTTP handler, default buffer pool
		/// and the standard JSON checkpoint store.
		/// </summary>
		public TransferClient(
			FileTransferSettings settings,
			ILogger logger = null)
			: this(
				settings,
				new BufferPool(),
				new CheckpointStore(
					new CheckpointJsonSerializer(),
					settings.CheckpointMinIntervalMs,
					logger),
				null,
				logger)
		{
		}

		/// <summary>
		/// Creates a client. <paramref name="handlers"/> may be null; the built-in
		/// HTTP handler is always registered (last, so custom handlers take
		/// precedence for the URLs they claim). Passed handlers are NOT disposed
		/// with the client, the built-in one is.
		/// </summary>
		public TransferClient(
			FileTransferSettings settings,
			BufferPool bufferPool,
			ICheckpointStore checkpointStore,
			IEnumerable<IProtocolHandler> handlers,
			ILogger logger = null)
			: this(settings, bufferPool, checkpointStore, handlers, logger, null)
		{
		}

		/// <summary>
		/// Full constructor including the testability seam for retry backoff
		/// delays (spec policy defaults when null).
		/// </summary>
		public TransferClient(
			FileTransferSettings settings,
			BufferPool bufferPool,
			ICheckpointStore checkpointStore,
			IEnumerable<IProtocolHandler> handlers,
			ILogger logger,
			Func<int, TimeSpan> backoffOverride)
		{
			this.settings = settings ?? throw new ArgumentNullException(nameof(settings));

			this.bufferPool = bufferPool ?? new BufferPool();

			this.checkpointStore = checkpointStore;

			this.logger = logger;

			this.backoffOverride = backoffOverride;

			ownsHandlers = handlers == null;

			if (handlers != null)
				this.handlers.AddRange(handlers);

			// The built-in HTTP handler is ALWAYS registered (spec §3: http+https
			// built in). Callers may pass additional handlers (fakes, future
			// plugins); the built-in stays last so custom handlers win for
			// schemes/hosts they claim, while real http(s) URLs keep working.
			this.handlers.Add(
				new HttpProtocolHandler(settings, this.bufferPool, logger));
		}

		/// <inheritdoc/>
		public event Action<TransferSnapshot> SnapshotChanged;

		/// <inheritdoc/>
		public async Task<string> BeginAsync(
			TransferRequest request,
			CancellationToken ct = default)
		{
			if (request == null)
				throw new ArgumentNullException(nameof(request));

			ValidateRequest(request);

			TransferJobRunner runner = CreateRunner(request, out string jobId);

			// Duplicate-destination guard among ACTIVE jobs (spec §3).
			lock (sync)
			{
				if (disposed)
					throw new ObjectDisposedException(nameof(TransferClient));

				if (activeDestinations.ContainsKey(request.DestinationPath))
				{
					string activeJobId = activeDestinations[request.DestinationPath];

					throw new InvalidOperationException(
						$"A transfer to '{request.DestinationPath}' is already active " +
						$"(job '{activeJobId}'). " +
						"Cancel it or wait for it to finish before re-downloading.");
				}

				activeDestinations[request.DestinationPath] = jobId;

				jobsById[jobId] = new JobHandle(runner);
			}

			// The runner owns the job from here (detached — the client tracks its
			// task for shutdown). When the job reaches Downloading, BeginAsync
			// returns (spec §3); fatal probe errors throw.
			StartRunner(runner, request, jobId);

			TransferSnapshot reached = await AwaitDownloadingOrTerminal(runner)
				.ConfigureAwait(false);

			switch (reached.Status)
			{
				case ETransferStatus.Failed:
					throw new InvalidOperationException(
						$"Transfer failed: {reached.Error}");

				case ETransferStatus.Cancelled:
					throw new OperationCanceledException(
						$"Transfer '{jobId}' was cancelled before it reached Downloading.");
			}

			return jobId;
		}

		/// <inheritdoc/>
		public Task<bool> PauseAsync(string jobId)
		{
			TransferJobRunner runner = GetRunner(jobId);

			if (runner == null)
				return Task.FromResult(false);

			return runner.EnqueueCommandAsync(ETransferCommand.PauseRequested);
		}

		/// <inheritdoc/>
		public Task<bool> ResumeAsync(string jobId, CancellationToken ct = default)
		{
			TransferJobRunner runner = GetRunner(jobId);

			if (runner == null)
				return Task.FromResult(false);

			return runner.EnqueueCommandAsync(ETransferCommand.ResumeRequested);
		}

		/// <inheritdoc/>
		public Task<bool> CancelAsync(string jobId, bool deletePartialFile = true)
		{
			TransferJobRunner runner = GetRunner(jobId);

			if (runner == null)
				return Task.FromResult(false);

			return runner.EnqueueCommandAsync(
				ETransferCommand.CancelRequested,
				deletePartialFile);
		}

		/// <inheritdoc/>
		public TransferSnapshot GetSnapshot(string jobId)
		{
			TransferJobRunner runner = GetRunner(jobId);

			return runner?.Publisher.Latest;
		}

		/// <inheritdoc/>
		public IReadOnlyList<TransferSnapshot> GetSnapshots()
		{
			lock (sync)
			{
				var result = new List<TransferSnapshot>(jobsById.Count);

				foreach (JobHandle handle in jobsById.Values)
				{
					TransferSnapshot snapshot = handle.Runner.Publisher.Latest;

					if (snapshot != null)
						result.Add(snapshot);
				}

				return result;
			}
		}

		/// <inheritdoc/>
		public IReadOnlyList<PersistedTransferDescriptor> DiscoverPersisted(string directory)
		{
			if (checkpointStore == null)
				return Array.Empty<PersistedTransferDescriptor>();

			return checkpointStore.DiscoverPersisted(directory);
		}

		/// <inheritdoc/>
		public Task<string> ResumePersistedAsync(
			PersistedTransferDescriptor descriptor,
			CancellationToken ct = default)
		{
			if (descriptor == null)
				throw new ArgumentNullException(nameof(descriptor));

			if (checkpointStore == null)
				throw new InvalidOperationException("No checkpoint store configured.");

			TransferCheckpoint checkpoint = checkpointStore.TryLoad(descriptor.CheckpointPath, ct);

			if (checkpoint == null)
			{
				throw new InvalidOperationException(
					$"Checkpoint '{descriptor.CheckpointPath}' is missing or corrupt; " +
					"start a fresh transfer instead.");
			}

			bool destinationExists = File.Exists(checkpoint.DestinationPath);

			long destinationLength = destinationExists
				? new FileInfo(checkpoint.DestinationPath).Length
				: -1;

			CheckpointRestorePlan plan = CheckpointRestoreLogic.Evaluate(
				checkpoint,
				destinationExists,
				destinationLength);

			if (plan.Status == ECheckpointRestoreStatus.FreshStartRequired)
			{
				throw new InvalidOperationException(
					$"Checkpoint restore rejected: {plan.Reason} " +
					"Start a fresh transfer instead.");
			}

			// Build a request from the checkpoint (the descriptor's URL may
			// have been rewritten by the caller).
			var request = new TransferRequest
			{
				Url = string.IsNullOrEmpty(descriptor.Url) ? checkpoint.Url : descriptor.Url,
				DestinationPath = checkpoint.DestinationPath,
				ExpectedChecksum = checkpoint.ExpectedChecksum,
				ChecksumType = checkpoint.ChecksumType,
				AllowStreamFallback = settings.AllowStreamFallback
			};

			TransferJobRunner runner = CreateRunner(request, out string jobId);

			runner.SeedFromCheckpoint(checkpoint);

			lock (sync)
			{
				if (disposed)
					throw new ObjectDisposedException(nameof(TransferClient));

				if (activeDestinations.ContainsKey(request.DestinationPath))
				{
					throw new InvalidOperationException(
						$"A transfer to '{request.DestinationPath}' is already active.");
				}

				activeDestinations[request.DestinationPath] = jobId;

				jobsById[jobId] = new JobHandle(runner);
			}

			StartRunner(runner, request, jobId);

			return Task.FromResult(jobId);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			List<JobHandle> runners;

			lock (sync)
			{
				if (disposed)
					return;

				disposed = true;

				runners = new List<JobHandle>(jobsById.Values);
			}

			// R10: abort every runner; checkpoints are flushed on the way out
			// so a process/editor restart can resume (S8). Wait briefly for the
			// flush to land before disposing the shared handlers.
			foreach (JobHandle handle in runners)
				handle.Runner.AbortForShutdown();

			foreach (JobHandle handle in runners)
			{
				try
				{
					Task task = handle.RunTask;

					task?.Wait(TimeSpan.FromSeconds(2));
				}
				catch
				{
				}
			}

			if (ownsHandlers)
			{
				foreach (IProtocolHandler handler in handlers)
					handler.Dispose();
			}
		}

		// ------------------------------------------------------------------
		// Internals
		// ------------------------------------------------------------------

		/// <summary>
		/// Starts the runner detached and tracks its task for shutdown. The
		/// destination guard is released when the runner reaches a terminal
		/// state (snapshots are published on every transition).
		/// </summary>
		private void StartRunner(TransferJobRunner runner, TransferRequest request, string jobId)
		{
			IProtocolHandler handler = ResolveHandler(new Uri(request.Url));

			// Task.Run detaches the runner onto the thread pool: BeginAsync
			// subscribes to the publisher before the runner can advance past
			// Probing, so a fast failure can never outrun the subscription and
			// BeginAsync's Downloading/terminal decision is race-free.
			Task runTask = Task.Run(() => runner.RunAsync(handler));

			lock (sync)
			{
				jobsById[jobId].RunTask = runTask;
			}

			_ = Task.Run(async () =>
			{
				try
				{
					await runTask.ConfigureAwait(false);
				}
				finally
				{
					lock (sync)
					{
						activeDestinations.Remove(request.DestinationPath);
					}
				}
			});
		}

		/// <summary>
		/// Resolves when the job's published status reaches Downloading or a
		/// terminal state — BeginAsync's return/throw decision point (spec §3).
		/// The publisher raises on every transition, so no transition is missed.
		/// </summary>
		private static async Task<TransferSnapshot> AwaitDownloadingOrTerminal(
			TransferJobRunner runner)
		{
			var reached = new TaskCompletionSource<TransferSnapshot>(
				TaskCreationOptions.RunContinuationsAsynchronously);

			void Handler(TransferSnapshot snapshot)
			{
				if (snapshot.Status == ETransferStatus.Downloading
					|| snapshot.Status == ETransferStatus.Failed
					|| snapshot.Status == ETransferStatus.Cancelled
					|| snapshot.Status == ETransferStatus.Completed)
				{
					reached.TrySetResult(snapshot);
				}
			}

			runner.Publisher.SnapshotChanged += Handler;

			try
			{
				TransferSnapshot latest = runner.Publisher.Latest;

				if (latest != null)
					Handler(latest);

				return await reached.Task.ConfigureAwait(false);
			}
			finally
			{
				runner.Publisher.SnapshotChanged -= Handler;
			}
		}

		private TransferJobRunner CreateRunner(TransferRequest request, out string jobId)
		{
			jobId = Guid.NewGuid().ToString("N");

			var publisher = new SnapshotPublisher();

			publisher.SnapshotChanged += snapshot => SnapshotChanged?.Invoke(snapshot);

			return new TransferJobRunner(
				jobId,
				request,
				settings,
				bufferPool,
				settings.WriteCheckpoints ? checkpointStore : null,
				publisher,
				logger,
				backoffOverride);
		}

		private IProtocolHandler ResolveHandler(Uri uri)
		{
			foreach (IProtocolHandler handler in handlers)
			{
				if (handler.CanHandle(uri))
					return handler;
			}

			throw new InvalidOperationException(
				$"No protocol handler can handle '{uri}'.");
		}

		private TransferJobRunner GetRunner(string jobId)
		{
			if (string.IsNullOrEmpty(jobId))
				return null;

			lock (sync)
			{
				JobHandle handle;

				return jobsById.TryGetValue(jobId, out handle) ? handle.Runner : null;
			}
		}

		private static void ValidateRequest(TransferRequest request)
		{
			if (string.IsNullOrEmpty(request.Url))
				throw new ArgumentException("TransferRequest.Url is required.");

			if (!Uri.TryCreate(request.Url, UriKind.Absolute, out Uri uri)
				|| (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
			{
				throw new ArgumentException(
					$"TransferRequest.Url is not an absolute http/https URI: '{request.Url}'.");
			}

			if (string.IsNullOrEmpty(request.DestinationPath))
				throw new ArgumentException("TransferRequest.DestinationPath is required.");

			if (request.ChecksumType != EChecksumType.None
				&& string.IsNullOrEmpty(request.ExpectedChecksum))
			{
				// A non-None checksum type without an expected checksum is a
				// no-op (nothing to verify against) — allowed.
			}
		}

		private sealed class JobHandle
		{
			public JobHandle(TransferJobRunner runner)
			{
				Runner = runner;
			}

			public TransferJobRunner Runner { get; }

			/// <summary>The detached runner task; set by StartRunner.</summary>
			public Task RunTask { get; set; }
		}
	}
}
