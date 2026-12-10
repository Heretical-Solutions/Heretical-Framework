using System;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Pipeline passes of the transfer actor (spec §4.2): the chunked pass
	/// (KnownSize windowed map + RangeDiscovery speculative frontier, including
	/// terminator handling and overshoot pruning) and the Stream pass (single
	/// GET copy loop). All of this runs on the runner thread — passes return to
	/// the main loop for completion / pause / cancel / failure / escalation.
	///
	/// The window scheduler is created fresh per pass: pause discards it along
	/// with the aborted fetches (D4), and the escalation drains it before the
	/// Stream restart.
	/// </summary>
	public sealed partial class TransferJobRunner
	{
		// Smallest 416'd range start seen before the total could be settled
		// (a 416 proves EOF ≤ start−1; combined with "everything before it is
		// fully written" it proves EOF == start−1 exactly). -1 = none pending.
		private long pendingTerminatorBound = -1;

		/// <summary>Why a chunked pass ended (internal control flow).</summary>
		private enum EChunkedPassExit
		{
			/// <summary>All chunks written — proceed to Finalizing.</summary>
			Completed,

			/// <summary>Pause applied — the outer loop parks.</summary>
			Paused,

			/// <summary>Cancel applied — the outer loop cancels (flag carried).</summary>
			Cancelled,

			/// <summary>Fatal failure — EnterFailed already ran.</summary>
			Failed,

			/// <summary>Mid-download 200 — escalate to the Stream pipeline (§4.2).</summary>
			Escalate,

			/// <summary>
			/// Job-level abort without a Cancel command (client shutdown, R10) —
			/// unwind to the caller's finally, which flushes the checkpoint.
			/// </summary>
			Aborted
		}

		/// <summary>A pass exit plus the cancel flag (async methods cannot have out parameters).</summary>
		private readonly struct ChunkedPassOutcome
		{
			private ChunkedPassOutcome(EChunkedPassExit exit, bool cancelDeletePartialFile)
			{
				Exit = exit;

				CancelDeletePartialFile = cancelDeletePartialFile;
			}

			public EChunkedPassExit Exit { get; }

			public bool CancelDeletePartialFile { get; }

			public static ChunkedPassOutcome Of(EChunkedPassExit exit)
			{
				return new ChunkedPassOutcome(exit, true);
			}

			public static ChunkedPassOutcome Cancelled(bool deletePartialFile)
			{
				return new ChunkedPassOutcome(EChunkedPassExit.Cancelled, deletePartialFile);
			}
		}

		// ------------------------------------------------------------------
		// Chunked pass (KnownSize + RangeDiscovery)
		// ------------------------------------------------------------------

		private async Task<ChunkedPassOutcome> RunChunkedPass(IProtocolHandler handler)
		{
			var scheduler = new ChunkWindowScheduler(
				settings.MaxChannels,
				settings.MaxChunkRetries,
				settings.MaxRetryDelayMs,
				backoffOverride);

			Uri uri = new Uri(resolvedUrl);

			long chunkSize = settings.ChunkSizeBytes;

			while (true)
			{
				// Command checkpoint (spec §4.1): before dispatching chunks.
				ECommandEffect command = DrainCommands(out bool drainedDeletePartialFile);

				if (command == ECommandEffect.Cancel)
				{
					jobCts.Cancel();

					await DrainScheduler(scheduler).ConfigureAwait(false);

					return ChunkedPassOutcome.Cancelled(drainedDeletePartialFile);
				}

				if (command == ECommandEffect.Pause)
				{
					// D4: drain the aborted in-flight fetches before parking —
					// each completion flips its chunk back to Pending (aborted;
					// never checkpointed as written) or Written (its storage
					// write had already completed). The pass restarts with a
					// fresh scheduler on resume.
					while (scheduler.InFlightCount > 0)
					{
						ChunkWindowScheduler.ChunkCompletion pending =
							await scheduler.WaitForCompletionAsync(CancellationToken.None)
								.ConfigureAwait(false);

						if (pending == null)
							continue;

						EChunkedPassExit drainExit = ProcessChunkCompletion(
							scheduler,
							(ChunkRange)pending.Chunk,
							pending.Error);

						// A fatal failure surfacing during the pause drain
						// overrides the pause (escalations do not — the chunk
						// is re-fetched after resume and escalates then).
						if (drainExit == EChunkedPassExit.Failed)
							return ChunkedPassOutcome.Of(EChunkedPassExit.Failed);
					}

					if (status == ETransferStatus.Failed)
						return ChunkedPassOutcome.Of(EChunkedPassExit.Failed);

					// Forced checkpoint on pause (spec §7): only now does the
					// chunk map reflect reality — every entry above flipped
					// either to Written (its storage write had completed) or
					// back to Pending (aborted, never checkpointed as written,
					// D4/R11). Saving earlier would freeze the in-flight
					// snapshot and resurrect aborted chunks on resume.
					// Flush first: a checkpointed chunk's bytes must already be
					// durable, or a kill right after the pause would resume
					// from a map that claims bytes the file never received
					// (buffered writes are invisible to any later opener).
					try
					{
						storage.HardFlush();
					}
					catch (Exception exception)
					{
						EnterFailed($"Could not flush destination on pause: {exception.Message}");

						return ChunkedPassOutcome.Of(EChunkedPassExit.Failed);
					}

					SaveCheckpoint(force: true);

					return ChunkedPassOutcome.Of(EChunkedPassExit.Paused);
				}

				// Job-level abort without a Cancel command (client shutdown,
				// R10): jobCts is cancelled, which also cancelled the fetch
				// token — in-flight fetches abort on their own and drain here
				// as ignored; the pass unwinds so RunAsync's finally can flush
				// the checkpoint for a later resume (S8). Without this check
				// the loop below would re-dispatch pending chunks with the
				// cancelled fetch token, each failing instantly, in a tight
				// spin that only ends when the disposed handler's SendAsync
				// throws ObjectDisposedException (observed: a ~2 s 100 %-CPU
				// spin per disposed client with in-flight downloads, ending in
				// a spurious Failed status).
				if (jobCts.IsCancellationRequested)
				{
					await DrainScheduler(scheduler).ConfigureAwait(false);

					return ChunkedPassOutcome.Of(EChunkedPassExit.Aborted);
				}

				// Dispatch pending chunks while channels are free.
				while (true)
				{
					ChunkRange next = NextPendingChunk(scheduler, chunkSize);

					if (next == null)
						break;

					if (!scheduler.TryDispatch(
						next,
						ct => FetchChunkAsync(handler, uri, next, ct),
						fetchToken))
					{
						break;
					}

					next.State = EChunkState.InFlight;
				}

				if (AllChunksWritten() && scheduler.InFlightCount == 0)
					return ChunkedPassOutcome.Of(EChunkedPassExit.Completed);

				if (scheduler.InFlightCount == 0 && NextPendingChunk(scheduler, chunkSize) == null)
				{
					// Defensive: nothing to dispatch and nothing in flight must
					// be impossible — fail instead of spinning forever.
					EnterFailed(
						"Internal error: no dispatchable chunks and nothing in flight.");

					return ChunkedPassOutcome.Of(EChunkedPassExit.Failed);
				}

				// Wait for the next completion, woken by the command signal or
				// the job CTS (either returns null). The 250 ms tick is the
				// fallback wake: it bounds the latency of commands that race
				// the signal reset to one tick (TickSpeedMeter on every wake
				// keeps the rate + snapshot stream alive, spec §4.7).
				ChunkWindowScheduler.ChunkCompletion completion =
					await scheduler.WaitForCompletionAsync(commandSignalCts.Token)
						.ConfigureAwait(false);

				if (completion == null)
				{
					TickSpeedMeter();

					continue;
				}

				TickSpeedMeter();

			EChunkedPassExit exit = ProcessChunkCompletion(
				scheduler,
				(ChunkRange)completion.Chunk,
				completion.Error);

			if (exit == EChunkedPassExit.Escalate)
			{
				// Mid-download 200 (spec §4.2): cancel the sibling chunked
				// fetches (the pass's fetch token, exactly like D4 abort-on-
				// pause) and observe every in-flight completion BEFORE the
				// outer loop truncates storage and restarts as Stream — no
				// delegate may write to the destination once the truncate
				// has run. Their completions drain as ignored; their chunks
				// flip back to Pending (the map is discarded on escalation
				// anyway). A retry backoff pending on the same token also
				// surfaces as a cancelled completion and drains here.
				// RetryLater is never invoked for the escalating chunk
				// itself, so no dispatch survives the drain.
				try
				{
					fetchCts?.Cancel();
				}
				catch (ObjectDisposedException)
				{
				}

				await DrainScheduler(scheduler).ConfigureAwait(false);

				// Fresh fetch token for the Stream pass; the cancelled one
				// would abort the body copy instantly.
				RenewFetchToken();

				return ChunkedPassOutcome.Of(EChunkedPassExit.Escalate);
			}

			if (exit != EChunkedPassExit.Completed)
				return ChunkedPassOutcome.Of(exit);
			}
		}

		/// <summary>
		/// The fetch delegate: pure I/O against the protocol handler plus the
		/// Interlocked byte counter (spec §4.1). Never touches runner state;
		/// the outcome is recorded on the chunk record and handed back through
		/// the scheduler's completion queue.
		/// </summary>
		private async Task FetchChunkAsync(
			IProtocolHandler handler,
			Uri uri,
			ChunkRange chunk,
			CancellationToken ct)
		{
			// Capture the pass's byte counter: after an escalation swap, this
			// delegate's still-queued Progress<T>.Report callbacks update a
			// discarded generation instead of the live counter.
			ByteCounter counter = bytesReceived;

			RangeFetchResult fetch = await handler.FetchRangeAsync(
				uri,
				chunk.Start,
				chunk.End,
				storage,
				new Progress<long>(n => counter.Add(n)),
				ct).ConfigureAwait(false);

			chunk.LastOutcome = fetch.Outcome;

			chunk.LastFinalEnd = fetch.FinalEnd;
		}

		/// <summary>
		/// Applies one chunk completion on the runner thread: state flips,
		/// checkpoint dirtying, retry classification (spec §8), RangeDiscovery
		/// terminator handling (short read / 416) and overshoot pruning, and the
		/// escalation outcome (mid-download 200, spec §4.2).
		/// Returns Completed to keep the pass looping.
		/// </summary>
		private EChunkedPassExit ProcessChunkCompletion(
			ChunkWindowScheduler scheduler,
			ChunkRange chunk,
			Exception error)
		{
			// 1. Aborted fetch (pause / cancel): discard — the chunk flips back
			//    to Pending and is NEVER checkpointed as written (D4/R11).
			if (error is OperationCanceledException)
			{
				chunk.State = EChunkState.Pending;

				scheduler.Complete(chunk, EChunkCompletionKind.Ignored, null, out _);

				PublishSnapshot(isTransition: false);

				return EChunkedPassExit.Completed;
			}

			// 2. Fetch fault: classify retryable vs fatal (spec §8).
			if (error != null)
			{
				bool jobFailed = scheduler.Complete(
					chunk,
					TransferErrorClassifier.IsRetryable(error)
						? EChunkCompletionKind.RetryableFailure
						: EChunkCompletionKind.FatalFailure,
					error,
					out bool retryScheduled);

				if (retryScheduled)
				{
					chunk.State = EChunkState.Pending;

					scheduler.RetryLater(chunk, fetchToken);

					PublishSnapshot(isTransition: false);

					return EChunkedPassExit.Completed;
				}

				if (jobFailed)
				{
					chunk.State = EChunkState.Failed;

					EnterFailed($"Chunk {chunk.Start}-{chunk.End} failed: {error.Message}");

					return EChunkedPassExit.Failed;
				}

				return EChunkedPassExit.Completed;
			}

			// 3. Outcome-based handling.
			switch (chunk.LastOutcome)
			{
				case ERangeFetchOutcome.Ok:
				{
					// The storage write completed inside the fetch — flip to
					// Written only now (D4/R11) and dirty the checkpoint.
					chunk.State = EChunkState.Written;

					checkpointDirty = true;

					scheduler.Complete(chunk, EChunkCompletionKind.Success, null, out _);

					// A deferred 416 terminator may now be provable.
					TrySettleTerminatorFromBound();

					PublishSnapshot(isTransition: false);

					return EChunkedPassExit.Completed;
				}

				case ERangeFetchOutcome.ShortRead:
				{
					scheduler.Complete(chunk, EChunkCompletionKind.Success, null, out _);

					if (mode == EAcquisitionMode.RangeDiscovery)
					{
						// Short read = terminator (spec §8): the read ended at
						// EOF, so this chunk's real end is the EOF offset —
						// exact knowledge, settles immediately.
						chunk.State = EChunkState.Written;

						checkpointDirty = true;

						SettleTerminator(chunk.LastFinalEnd);
					}
					else
					{
						// A KnownSize map must never short-read (map/server
						// mismatch) — treat as fatal per the §8 spirit.
						chunk.State = EChunkState.Failed;

						EnterFailed(
							$"Chunk {chunk.Start}-{chunk.End} short-read inside a " +
							"KnownSize map (server/map mismatch).");

						return EChunkedPassExit.Failed;
					}

					PublishSnapshot(isTransition: false);

					return EChunkedPassExit.Completed;
				}

				case ERangeFetchOutcome.RangeNotSatisfiable:
				{
					scheduler.Complete(chunk, EChunkCompletionKind.Ignored, null, out _);

					if (mode == EAcquisitionMode.RangeDiscovery)
					{
						// 416 = terminator signal (spec §8): the requested range
						// is fully past EOF (EOF ≤ start−1). The chunk wrote no
						// bytes and leaves the map.
						chunks.Remove(chunk);

						// EOF == start−1 only once every chunk before it is
						// fully written (completion order is not guaranteed, so
						// a later chunk's 416 can arrive while an earlier,
						// straddling chunk is still in flight — defer then).
						RecordTerminatorBound(chunk.Start);

						TrySettleTerminatorFromBound();
					}
					else
					{
						// 416 inside a KnownSize map is fatal (§8).
						chunk.State = EChunkState.Failed;

						EnterFailed(
							$"Server answered 416 for chunk {chunk.Start}-{chunk.End} " +
							"inside a KnownSize map (map/server mismatch, spec §8).");

						return EChunkedPassExit.Failed;
					}

					PublishSnapshot(isTransition: false);

					return EChunkedPassExit.Completed;
				}

				case ERangeFetchOutcome.FullContentInsteadOfRange:
				{
					// Mid-download 200: the handler did not consume the body;
					// the runner escalates to Stream exactly once (spec §4.2).
					scheduler.Complete(chunk, EChunkCompletionKind.Escalation, null, out _);

					return EChunkedPassExit.Escalate;
				}
			}

			return EChunkedPassExit.Completed;
		}

		/// <summary>
		/// Records a 416 upper bound: the smallest range start that provably
		/// lies at or past EOF. The exact EOF is this bound − 1, but only once
		/// everything before the bound is written.
		/// </summary>
		private void RecordTerminatorBound(long rangeStart)
		{
			if (pendingTerminatorBound < 0 || rangeStart < pendingTerminatorBound)
				pendingTerminatorBound = rangeStart;
		}

		/// <summary>
		/// Settles the deferred 416 terminator once every chunk before the bound
		/// is written (runner thread; called after each completion). Chunks at
		/// or beyond the bound provably wrote nothing (the map is contiguous
		/// from 0 with chunk-size steps, so the first gap below the bound would
		/// still be pending or in flight).
		/// </summary>
		private void TrySettleTerminatorFromBound()
		{
			if (discoveryComplete || pendingTerminatorBound < 0)
				return;

			for (int i = 0; i < chunks.Count; i++)
			{
				ChunkRange candidate = chunks[i];

				if (candidate.Start >= pendingTerminatorBound)
					break; // past-EOF candidates settle nothing

				if (candidate.State != EChunkState.Written)
					return; // an earlier chunk is still pending/in flight
			}

			SettleTerminator(pendingTerminatorBound - 1);
		}

		/// <summary>
		/// RangeDiscovery terminator (spec §4.2): records the exact total
		/// (learned exactly once — S5 exit criteria), prunes speculative chunks
		/// past EOF and shrinks any chunk straddling the EOF to the bytes that
		/// actually exist. In-flight pruned chunks are marked Cancelled; their
		/// completions drain as ignored and their partial bytes land in the
		/// speculative tail, which is trimmed away at finalize.
		/// </summary>
		private void SettleTerminator(long finalEnd)
		{
			if (discoveryComplete)
				return;

			discoveryComplete = true;

			totalBytes = finalEnd + 1;

			pendingTerminatorBound = -1;

			checkpointDirty = true;

			for (int i = chunks.Count - 1; i >= 0; i--)
			{
				ChunkRange candidate = chunks[i];

				if (candidate.Start >= totalBytes)
				{
					if (candidate.State == EChunkState.InFlight)
						candidate.State = EChunkState.Cancelled;

					chunks.RemoveAt(i);
				}
				else if (candidate.End > finalEnd)
				{
					candidate.ShrinkTo(finalEnd);
				}
			}
		}

		private ChunkRange NextPendingChunk(ChunkWindowScheduler scheduler, long chunkSize)
		{
			if (mode == EAcquisitionMode.KnownSize)
			{
				for (int i = 0; i < chunks.Count; i++)
				{
					ChunkRange candidate = chunks[i];

					if (candidate.State == EChunkState.Pending
						&& !scheduler.IsActive(candidate))
					{
						return candidate;
					}
				}

				return null;
			}

			// RangeDiscovery: dispatch pending chunks in order; while the
			// terminator has not been observed, append speculative chunks at
			// the frontier as the window advances (spec §4.2).
			for (int i = 0; i < chunks.Count; i++)
			{
				ChunkRange candidate = chunks[i];

				if (candidate.State == EChunkState.Pending
					&& !scheduler.IsActive(candidate))
				{
					return candidate;
				}
			}

			if (!discoveryComplete)
			{
				// Bounded speculative window (spec §4.2, R3): the unwritten
				// suffix (everything from the first not-yet-written chunk to
				// the frontier) is capped at MaxChannels − 1. Every request
				// that starts past EOF lives in that suffix — including the
				// chunk whose 416/short read discovers the terminator — so
				// capping the suffix at MaxChannels − 1 is what bounds the
				// overshoot to MaxChannels − 1 wasted requests. A window of
				// MaxChannels would let one extra speculative append squeeze
				// in before the discovery settles (the discoverer's own
				// channel is NOT extra: it is inside the suffix).
				if (chunks.Count > 0)
				{
					int firstUnwritten = -1;

					for (int i = 0; i < chunks.Count; i++)
					{
						if (chunks[i].State != EChunkState.Written)
						{
							firstUnwritten = i;

							break;
						}
					}

					if (firstUnwritten >= 0
						&& chunks.Count - firstUnwritten >= settings.MaxChannels - 1)
					{
						return null;
					}
				}

				long frontier = chunks.Count > 0
					? chunks[chunks.Count - 1].End + 1
					: checkpointFrontierOffset >= 0 ? checkpointFrontierOffset : 0;

				// A recorded 416 proves EOF ≤ pendingTerminatorBound − 1: a
				// request at or past the bound is guaranteed waste. The bound
				// settles (and discovery completes) as soon as every chunk
				// before it is written, so blocking appends here cannot stall
				// the pipeline — but it stops re-append creep while the
				// prefix is still in flight.
				if (pendingTerminatorBound >= 0 && frontier >= pendingTerminatorBound)
					return null;

				var chunk = new ChunkRange(frontier, frontier + chunkSize - 1);

				chunks.Add(chunk);

				return chunk;
			}

			return null;
		}

		private bool AllChunksWritten()
		{
			if (chunks == null)
				return false;

			for (int i = 0; i < chunks.Count; i++)
			{
				if (chunks[i].State != EChunkState.Written)
					return false;
			}

			// RangeDiscovery completes only after the terminator settled the
			// map (no more speculative appends).
			return mode != EAcquisitionMode.RangeDiscovery || discoveryComplete;
		}

		/// <summary>
		/// Drains the scheduler after a cancel: every in-flight fetch completes
		/// (normally with an abort) and is completed as ignored, so no delegate
		/// touches storage after the runner proceeds to teardown.
		/// </summary>
		private static async Task DrainScheduler(ChunkWindowScheduler scheduler)
		{
			while (scheduler.InFlightCount > 0)
			{
				ChunkWindowScheduler.ChunkCompletion completion =
					await scheduler.WaitForCompletionAsync(CancellationToken.None)
						.ConfigureAwait(false);

				if (completion == null)
					continue;

				scheduler.Complete(completion.Chunk, EChunkCompletionKind.Ignored, null, out _);
			}
		}

		// ------------------------------------------------------------------
		// Stream pass (spec §4.2): single GET copy loop
		// ------------------------------------------------------------------

		private async Task<ChunkedPassOutcome> RunStreamPass(IProtocolHandler handler)
		{
			Uri uri = new Uri(resolvedUrl);

			ByteCounter counter = bytesReceived;

			var progress = new Progress<long>(n => counter.Add(n));

			// The copy runs detached; pause/cancel abort it via the fetch token
			// and the abandoned task is drained below (its late writes are
			// re-truncated by the next pass / the cancel teardown).
			Task<long> copyTask = handler.CopyBodyAsync(
				uri,
				new PositionalWriteStream(storage),
				progress,
				fetchToken);

			while (true)
			{
				ECommandEffect command = DrainCommands(out bool drainedDeletePartialFile);

				if (command == ECommandEffect.Cancel)
				{
					jobCts.Cancel();

					try
					{
						await copyTask.ConfigureAwait(false);
					}
					catch
					{
					}

					return ChunkedPassOutcome.Cancelled(drainedDeletePartialFile);
				}

				// Job-level abort without a Cancel command (client shutdown,
				// R10): jobCts is cancelled, which also cancelled the fetch
				// token — join the aborted copy and unwind so RunAsync's
				// finally can flush the checkpoint for a later resume (S8).
				// Without this check the loop would spin forever on the
				// already-cancelled command signal / completed copy task.
				if (jobCts.IsCancellationRequested)
				{
					try
					{
						await copyTask.ConfigureAwait(false);
					}
					catch
					{
					}

					return ChunkedPassOutcome.Of(EChunkedPassExit.Aborted);
				}

				if (command == ECommandEffect.Pause)
				{
					// D4: the abandoned body copy is joined before parking, so
					// no late write lands after the pause took effect (and
					// none after teardown on dispose).
					try
					{
						await copyTask.ConfigureAwait(false);
					}
					catch
					{
					}

					return ChunkedPassOutcome.Of(EChunkedPassExit.Paused);
				}

				// Wait for the copy to finish, a command signal, or the 250 ms
				// fallback tick. Awaiting a cancelled signal Task would throw,
				// so WhenAny gets both the signal and the tick and the winners
				// are only ever OBSERVED, never awaited.
				Task finished = await Task
					.WhenAny(
						copyTask,
						Task.Delay(Timeout.Infinite, commandSignalCts.Token),
						Task.Delay(TickInterval))
					.ConfigureAwait(false);

				// Tick on every wake: commands, completions and the 250 ms
				// fallback all refresh the speed + snapshot stream (§4.7).

				if (finished == copyTask)
				{
					if (copyTask.IsCanceled)
						continue; // abort — the command is drained next loop

					if (copyTask.IsFaulted)
					{
						Exception error = copyTask.Exception?.InnerException
							?? copyTask.Exception;

						if (error is OperationCanceledException)
							continue;

						EnterFailed($"Stream copy failed: {error?.Message}");

						return ChunkedPassOutcome.Of(EChunkedPassExit.Failed);
					}

					return ChunkedPassOutcome.Of(EChunkedPassExit.Completed);
				}

				TickSpeedMeter();
			}
		}

		/// <summary>
		/// Adapts the positional storage to a sequential <see cref="System.IO.Stream"/>
		/// for <see cref="IProtocolHandler.CopyBodyAsync"/> (Stream mode writes
		/// consecutively from offset 0).
		/// </summary>
		private sealed class PositionalWriteStream : System.IO.Stream
		{
			private readonly ITransferStorage inner;

			private long position;

			public PositionalWriteStream(ITransferStorage inner)
			{
				this.inner = inner;
			}

			public override bool CanWrite
			{
				get { return true; }
			}

			public override async Task WriteAsync(
				byte[] buffer,
				int offset,
				int count,
				CancellationToken cancellationToken)
			{
				await inner
					.WriteAsync(position, CopyOf(buffer, offset, count), count, cancellationToken)
					.ConfigureAwait(false);

				position += count;
			}

			public override void Write(byte[] buffer, int offset, int count)
			{
				WriteAsync(buffer, offset, count, CancellationToken.None)
					.GetAwaiter()
					.GetResult();
			}

			public override void Flush()
			{
				inner.HardFlush();
			}

			// The positional sink writes the passed buffer before the handler
			// reuses it (the handler awaits each write), so a zero-offset write
			// of the pooled buffer is passed through without copying.
			private static byte[] CopyOf(byte[] buffer, int offset, int count)
			{
				if (offset == 0)
					return buffer;

				var copy = new byte[count];

				Buffer.BlockCopy(buffer, offset, copy, 0, count);

				return copy;
			}

			public override bool CanRead
			{
				get { return false; }
			}

			public override bool CanSeek
			{
				get { return false; }
			}

			public override long Length
			{
				get { throw new NotSupportedException(); }
			}

			public override long Position
			{
				get { return position; }
				set { throw new NotSupportedException(); }
			}

			public override int Read(byte[] buffer, int offset, int count)
			{
				throw new NotSupportedException();
			}

			public override long Seek(long offset, System.IO.SeekOrigin origin)
			{
				throw new NotSupportedException();
			}

			public override void SetLength(long value)
			{
				throw new NotSupportedException();
			}
		}
	}
}
