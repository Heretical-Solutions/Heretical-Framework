using System;
using System.Collections.Concurrent;
using System.Threading;

namespace HereticalSolutions.Networking.FileTransfer.Unity
{
	/// <summary>
	/// Thread-safe FIFO dispatcher that marshals work from arbitrary
	/// (thread-pool) threads onto a single consumer thread (R7, spec §4.3).
	///
	/// The core <see cref="ITransferClient.SnapshotChanged"/> event is raised on
	/// thread-pool threads. Unity API and IMGUI rendering are main-thread only,
	/// so consumers post the incoming snapshots here and pump the queue from the
	/// main thread (<see cref="TransferClientBehaviour.Update"/>,
	/// <c>EditorApplication.update</c>, or any other main-thread pump).
	///
	/// The dispatcher is engine-independent on purpose (no UnityEngine
	/// reference): the ordering/threading contract is NUnit-testable and the
	/// same type serves editor windows, MonoBehaviours and future consumers.
	/// <see cref="SnapshotMarshallingForwarder"/> adapts it to snapshot events.
	/// </summary>
	public sealed class MainThreadDispatcher : IDisposable
	{
		private readonly ConcurrentQueue<Action> queue = new ConcurrentQueue<Action>();

		/// <summary>
		/// Managed thread id of the first <see cref="Pump"/> caller, treated as
		/// the dispatcher's owner thread. -1 until the first pump.
		/// </summary>
		private int boundThreadId = -1;

		private volatile bool disposed;

		/// <summary>
		/// Managed thread id of the thread the dispatcher is bound to, or -1
		/// before the first <see cref="Pump"/>.
		/// </summary>
		public int OwnerThreadId
		{
			get { return boundThreadId; }
		}

		/// <summary>Number of actions currently waiting to be pumped.</summary>
		public int PendingCount
		{
			get { return queue.Count; }
		}

		/// <summary>
		/// Enqueues an action for execution on the pump thread. Safe to call
		/// from any thread, at any time. Posting to a disposed dispatcher is a
		/// silent no-op (late snapshots from a dying client must not crash the
		/// editor during shutdown / domain reload, R10).
		/// </summary>
		public void Post(Action action)
		{
			if (action == null)
				throw new ArgumentNullException(nameof(action));

			if (disposed)
				return;

			queue.Enqueue(action);
		}

		/// <summary>
		/// Executes up to <paramref name="maxActionsPerPump"/> queued actions in
		/// FIFO order on the calling thread. The first call binds the dispatcher
		/// to that thread; subsequent calls from any other thread throw
		/// (marshalling silently splitting across two threads is a bug, not a
		/// supported mode).
		/// </summary>
		/// <returns>Number of actions executed this call.</returns>
		public int Pump(int maxActionsPerPump = int.MaxValue)
		{
			if (disposed)
				return 0;

			if (maxActionsPerPump < 1)
				maxActionsPerPump = 1;

			int callerThreadId = Thread.CurrentThread.ManagedThreadId;

			int existing = Interlocked.CompareExchange(
				ref boundThreadId,
				callerThreadId,
				-1);

			if (existing != -1 && existing != callerThreadId)
			{
				throw new InvalidOperationException(
					$"{nameof(MainThreadDispatcher)} is bound to thread {existing} " +
					$"but was pumped from thread {callerThreadId}.");
			}

			int pumped = 0;

			while (pumped < maxActionsPerPump
				&& queue.TryDequeue(out Action action))
			{
				action();

				pumped++;
			}

			return pumped;
		}

		/// <summary>
		/// Drops all pending actions and stops accepting new ones. Idempotent.
		/// </summary>
		public void Dispose()
		{
			if (disposed)
				return;

			disposed = true;

			while (queue.TryDequeue(out _))
			{
			}
		}
	}
}
