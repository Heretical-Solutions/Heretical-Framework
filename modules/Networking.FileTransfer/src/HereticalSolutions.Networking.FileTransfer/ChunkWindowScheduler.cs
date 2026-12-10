using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// How a completed chunk fetch ended, as decided by the pipeline (runner
	/// thread) when it calls <see cref="ChunkWindowScheduler.Complete"/>.
	/// </summary>
	public enum EChunkCompletionKind
	{
		/// <summary>Chunk written; the slot frees for the next dispatch.</summary>
		Success,

		/// <summary>
		/// Retryable failure (spec §8). The scheduler either re-invokes the work
		/// delegate after exponential backoff (2^attempt s + 0–1 s jitter, capped
		/// at MaxRetryDelay) or, when the per-chunk retry budget is exhausted,
		/// fails the job (permanent failure beats silent corruption, §4.5).
		/// </summary>
		RetryableFailure,

		/// <summary>
		/// Fatal failure: the job fails immediately. Draining in-flight siblings
		/// that complete afterwards are <see cref="Ignored"/>.
		/// </summary>
		FatalFailure,

		/// <summary>
		/// The ranged fetch reported "200 instead of 206"
		/// (<see cref="ERangeFetchOutcome.FullContentInsteadOfRange"/>). The
		/// runner escalates to the Stream pipeline exactly once (spec §4.2).
		/// </summary>
		Escalation,

		/// <summary>
		/// The fetch finished but its result no longer matters (job already
		/// failed/escalated, fetch aborted by pause/cancel, or a speculative
		/// overshoot chunk pruned by the RangeDiscovery terminator). The slot
		/// frees; nothing else happens.
		/// </summary>
		Ignored
	}
}

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Owns the in-flight fetch set (≤ MaxChannels), per-chunk attempt counters
	/// and the retry policy (spec §4.5, §8).
	///
	/// Threading model: all state-mutating methods
	/// (<see cref="TryDispatch"/>/<see cref="Complete"/>/<see cref="RetryLater"/>)
	/// are called from the runner only — the runner is the single mutator
	/// (spec S4 note). The dispatched work delegates are pure I/O: they run on
	/// thread-pool threads, touch no job state, and hand their outcome back via
	/// a lock-protected completion queue; monotonic byte counters are bumped by
	/// the delegates with <see cref="Interlocked"/> (spec §4.1).
	/// </summary>
	public sealed class ChunkWindowScheduler
	{
		private readonly int maxChannels;

		private readonly int maxRetries;

		private readonly int maxRetryDelayMs;

		private readonly Func<int, TimeSpan> backoffOverride;

		private readonly Random random = new Random();

		private readonly object sync = new object();

		private readonly Queue<ChunkCompletion> completionQueue = new Queue<ChunkCompletion>();

		private readonly Dictionary<object, ChunkRecord> records = new Dictionary<object, ChunkRecord>();

		private int inFlight;

		private TaskCompletionSource<bool> completionSignal;

		/// <summary>Creates a scheduler with the spec's retry policy.</summary>
		public ChunkWindowScheduler(int maxChannels, int maxRetries, int maxRetryDelayMs)
			: this(maxChannels, maxRetries, maxRetryDelayMs, null)
		{
		}

		/// <summary>
		/// Creates a scheduler. <paramref name="backoffOverride"/> replaces the
		/// backoff-delay computation (testability seam: tests pass a zero delay
		/// and assert the policy separately against
		/// <see cref="TransferErrorClassifier.ComputeBackoff"/>).
		/// </summary>
		public ChunkWindowScheduler(
			int maxChannels,
			int maxRetries,
			int maxRetryDelayMs,
			Func<int, TimeSpan> backoffOverride)
		{
			if (maxChannels < 1)
				throw new ArgumentOutOfRangeException(nameof(maxChannels));

			if (maxRetries < 0)
				throw new ArgumentOutOfRangeException(nameof(maxRetries));

			this.maxChannels = maxChannels;

			this.maxRetries = maxRetries;

			this.maxRetryDelayMs = maxRetryDelayMs;

			this.backoffOverride = backoffOverride;
		}

		/// <summary>
		/// Number of chunks occupying a channel (in flight or waiting out a
		/// retry backoff).
		/// </summary>
		public int InFlightCount
		{
			get
			{
				lock (sync)
				{
					return inFlight;
				}
			}
		}

		/// <summary>True while a completion is waiting to be drained by the runner.</summary>
		public bool HasPendingCompletions
		{
			get
			{
				lock (sync)
				{
					return completionQueue.Count > 0;
				}
			}
		}

		/// <summary>
		/// Whether <paramref name="chunk"/> is active (in flight or awaiting a
		/// retry backoff). The runner skips active chunks when scanning for the
		/// next dispatch.
		/// </summary>
		public bool IsActive(object chunk)
		{
			lock (sync)
			{
				return records.ContainsKey(chunk);
			}
		}

		/// <summary>
		/// Dispatches <paramref name="work"/> for <paramref name="chunk"/> when a
		/// channel is free. The work delegate receives the current fetch token
		/// and returns nothing; its outcome is reported by the runner via
		/// <see cref="Complete"/> after the delegate finishes.
		/// </summary>
		public bool TryDispatch(
			object chunk,
			Func<CancellationToken, Task> work,
			CancellationToken fetchToken)
		{
			lock (sync)
			{
				if (inFlight >= maxChannels)
					return false;

				if (records.ContainsKey(chunk))
					return false; // already active (in flight / awaiting retry)

				records[chunk] = new ChunkRecord(work);

				inFlight++;
			}

			RunChunkAsync(chunk, work, fetchToken);

			return true;
		}

		/// <summary>
		/// Applies the outcome of a completed fetch (runner thread only).
		/// Retryable failures keep the chunk's record (call
		/// <see cref="RetryLater"/> to re-occupy a channel after the backoff)
		/// and return false — until the retry budget is exhausted, which fails
		/// the job (returns true). Fatal failures return true immediately.
		/// Success, escalation and ignored outcomes free the slot and return
		/// false.
		/// </summary>
		/// <returns>True when the job must stop (fatal / retries exhausted).</returns>
		public bool Complete(
			object chunk,
			EChunkCompletionKind kind,
			Exception error,
			out bool retryScheduled)
		{
			retryScheduled = false;

			lock (sync)
			{
				inFlight--;

				if (kind == EChunkCompletionKind.RetryableFailure)
				{
					ChunkRecord record = records[chunk];

					record.Attempts++;

					if (record.Attempts <= maxRetries)
					{
						retryScheduled = true;

						return false;
					}

					// Budget exhausted: terminal for the job (§4.5).
					records.Remove(chunk);

					return true;
				}

				records.Remove(chunk);

				return kind == EChunkCompletionKind.FatalFailure;
			}
		}

		/// <summary>
		/// Re-occupies a channel for <paramref name="chunk"/> and re-invokes its
		/// work delegate after the backoff delay for its current attempt count
		/// (2^attempt s + 0–1 s jitter, capped — spec §4.5). Call after
		/// <see cref="Complete"/> returned with retryScheduled = true. A token
		/// cancellation during the backoff surfaces as a cancelled completion so
		/// the runner's drain stays consistent.
		/// </summary>
		public void RetryLater(object chunk, CancellationToken fetchToken)
		{
			Func<CancellationToken, Task> work;

			int attempt;

			lock (sync)
			{
				ChunkRecord record = records[chunk];

				work = record.Work;

				attempt = record.Attempts;

				inFlight++;
			}

			TimeSpan delay = backoffOverride != null
				? backoffOverride(attempt)
				: TransferErrorClassifier.ComputeBackoff(attempt, maxRetryDelayMs, random);

			RunRetryAsync(chunk, work, delay, fetchToken);
		}

		/// <summary>
		/// Number of recorded attempts for <paramref name="chunk"/> (runner
		/// thread; surfaced for tests and diagnostics).
		/// </summary>
		public int GetAttempts(object chunk)
		{
			lock (sync)
			{
				ChunkRecord record;

				return records.TryGetValue(chunk, out record) ? record.Attempts : 0;
			}
		}

		/// <summary>
		/// Awaits the next chunk completion and returns it. When the token is
		/// cancelled while waiting, returns null instead of throwing so the
		/// runner's drain loop stays in control of cancellation handling.
		/// </summary>
		public async Task<ChunkCompletion> WaitForCompletionAsync(CancellationToken ct)
		{
			while (true)
			{
				Task signal;

				lock (sync)
				{
					if (completionQueue.Count > 0)
						return completionQueue.Dequeue();

					if (completionSignal == null)
						completionSignal = new TaskCompletionSource<bool>(
							TaskCreationOptions.RunContinuationsAsynchronously);

					signal = completionSignal.Task;
				}

				Task finished = await Task
					.WhenAny(signal, Task.Delay(Timeout.Infinite, ct))
					.ConfigureAwait(false);

				if (finished != signal)
					return null; // cancelled (tick / command / job abort)
			}
		}

		/// <summary>Outcome of one finished fetch, handed from the work delegate to the runner.</summary>
		public sealed class ChunkCompletion
		{
			internal ChunkCompletion(object chunk, Exception error)
			{
				Chunk = chunk;

				Error = error;
			}

			/// <summary>The chunk key passed to <see cref="TryDispatch"/>.</summary>
			public object Chunk { get; }

			/// <summary>
			/// The exception the work delegate finished with (null = the
			/// delegate completed; the pipeline decides the completion kind from
			/// the fetch outcome it recorded on the chunk).
			/// <see cref="OperationCanceledException"/> here means the fetch was
			/// aborted (pause/cancel) — the runner drains it as
			/// <see cref="EChunkCompletionKind.Ignored"/>.
			/// </summary>
			public Exception Error { get; }
		}

		private sealed class ChunkRecord
		{
			public ChunkRecord(Func<CancellationToken, Task> work)
			{
				Work = work;
			}

			public Func<CancellationToken, Task> Work { get; }

			public int Attempts { get; set; }
		}

		private async void RunChunkAsync(
			object chunk,
			Func<CancellationToken, Task> work,
			CancellationToken fetchToken)
		{
			Exception error = null;

			try
			{
				await work(fetchToken).ConfigureAwait(false);
			}
			catch (Exception exception)
			{
				error = exception;
			}

			EnqueueCompletion(new ChunkCompletion(chunk, error));
		}

		private async void RunRetryAsync(
			object chunk,
			Func<CancellationToken, Task> work,
			TimeSpan delay,
			CancellationToken fetchToken)
		{
			Exception error = null;

			try
			{
				await Task.Delay(delay, fetchToken).ConfigureAwait(false);

				await work(fetchToken).ConfigureAwait(false);
			}
			catch (Exception exception)
			{
				error = exception;
			}

			EnqueueCompletion(new ChunkCompletion(chunk, error));
		}

		private void EnqueueCompletion(ChunkCompletion completion)
		{
			TaskCompletionSource<bool> signal;

			lock (sync)
			{
				completionQueue.Enqueue(completion);

				signal = completionSignal;

				completionSignal = null;
			}

			// Released outside the lock; RunContinuationsAsynchronously keeps
			// the completing I/O thread free of runner work.
			signal?.TrySetResult(true);
		}
	}
}
