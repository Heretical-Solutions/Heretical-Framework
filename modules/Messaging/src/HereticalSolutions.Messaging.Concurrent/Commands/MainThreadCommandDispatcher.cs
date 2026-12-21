using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Messaging.Concurrent
{
	/// <summary>
	/// A bounded multi-producer/single-consumer queue of
	/// <see cref="MainThreadCommand"/>s, drained on the owning thread
	/// (typically main) by <see cref="Pump"/>/<see cref="PumpAsync"/>.
	/// </summary>
	/// <remarks>
	/// Producers may <see cref="Enqueue"/> from any thread (queue lock
	/// only). Exactly one owner thread pumps. Commands are dequeued under
	/// the lock and executed OUTSIDE it, so executed delegates may
	/// re-enqueue (or use any bus) without deadlocking — the same
	/// lock-domain rule as the concurrent bus mailbox.
	///
	/// Bounded by construction: <see cref="Enqueue"/> returns false when
	/// full (backpressure is the producer's policy: retry, drop, wait).
	///
	/// Commands allocate (heap object; completion task only on demand) —
	/// they are for occasional cross-thread WORK handoff. Per-message
	/// traffic belongs in the bus mailbox, not here.
	/// </remarks>
	public class MainThreadCommandDispatcher
	{
		public const int DEFAULT_CAPACITY = 1024;

		private readonly Queue<MainThreadCommand> queue;

		private readonly object queueLock;

		private readonly int capacity;

		public MainThreadCommandDispatcher(
			int capacity = DEFAULT_CAPACITY)
		{
			if (capacity < 1)
			{
				throw new ArgumentException(
					$"CAPACITY MUST BE >= 1, WAS: {capacity}",
					nameof(capacity));
			}

			this.capacity = capacity;

			queue = new Queue<MainThreadCommand>(
				capacity);

			queueLock = new object();
		}

		/// <summary>
		/// Queued commands awaiting execution.
		/// </summary>
		public int PendingCount
		{
			get
			{
				lock (queueLock)
				{
					return queue.Count;
				}
			}
		}

		/// <summary>
		/// Enqueues a command (thread-safe). False when the queue is full
		/// or the command is not in <see cref="ECommandStatus.QUEUED"/>
		/// state (already executed commands are one-shot).
		/// </summary>
		public bool Enqueue(
			MainThreadCommand command)
		{
			if (command == null)
			{
				throw new ArgumentNullException(
					nameof(command));
			}

			if (command.Status != ECommandStatus.QUEUED)
			{
				return false;
			}

			lock (queueLock)
			{
				if (queue.Count >= capacity)
				{
					return false;
				}

				queue.Enqueue(
					command);

				return true;
			}
		}

		/// <summary>
		/// Executes queued commands in FIFO order on the calling thread and
		/// returns how many were executed. Snapshot semantics: commands
		/// enqueued during the pump (e.g. from a running command) wait for
		/// the next pump. Synchronous commands run inline; asynchronous
		/// commands are STARTED (their completion is observed via each
		/// command's <see cref="MainThreadCommand.Completion"/>).
		/// A throwing command transitions to
		/// <see cref="ECommandStatus.FAILED"/> and the exception propagates
		/// to the pump's caller; remaining commands stay queued.
		/// </summary>
		public int Pump()
		{
			int snapshot;

			lock (queueLock)
			{
				snapshot = queue.Count;
			}

			int executed = 0;

			for (int i = 0; i < snapshot; i++)
			{
				MainThreadCommand command;

				lock (queueLock)
				{
					if (queue.Count == 0)
					{
						break;
					}

					command = queue.Dequeue();
				}

				if (command.Async)
				{
					// Fire-and-forget: failures land on the command's
					// status and completion task, not on the pump.
					var _ = command.ExecuteAsync(
						null);
				}
				else
				{
					command.Execute();
				}

				executed++;
			}

			return executed;
		}

		/// <summary>
		/// <see cref="Pump"/>, but awaits asynchronous commands in order
		/// (FIFO is preserved for the async completion too). The async tail
		/// is passed to every command's
		/// <see cref="MainThreadCommand.ExecuteAsync"/>.
		/// </summary>
		public async Task<int> PumpAsync(
			AsyncExecutionContext asyncContext)
		{
			int snapshot;

			lock (queueLock)
			{
				snapshot = queue.Count;
			}

			int executed = 0;

			for (int i = 0; i < snapshot; i++)
			{
				MainThreadCommand command;

				lock (queueLock)
				{
					if (queue.Count == 0)
					{
						break;
					}

					command = queue.Dequeue();
				}

				if (command.Async)
				{
					await command.ExecuteAsync(
						asyncContext);
				}
				else
				{
					command.Execute();
				}

				executed++;
			}

			return executed;
		}
	}
}
