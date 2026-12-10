using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Delegates;

namespace HereticalSolutions.FSM.Concurrent
{
	/// <summary>
	/// Serializes access to an <see cref="IFSMStateMachine{TKey, TBaseState}"/>.
	/// A single logical operation — one transition together with the queue
	/// drain that follows it — runs to completion inside one coordination
	/// gate before the next operation begins, so transitions, queue drains,
	/// and the observer callbacks they publish cannot interleave across
	/// threads. Queueing is separate from firing: <see cref="ScheduleTransition"/>
	/// hands the request to this decorator's own scheduling queue and never
	/// waits for the gate, so it is safe from any caller.
	/// </summary>
	/// <typeparam name="TKey">The key type for states and transitions.</typeparam>
	/// <typeparam name="TBaseState">
	/// The base state type. Must implement <see cref="IFSMState"/>.
	/// </typeparam>
	/// <remarks>
	/// <para>
	/// Coordination. A logical operation is one transition together with
	/// the queue drain that follows it. <see cref="Handle"/>,
	/// <see cref="TransitToImmediately"/> and
	/// <see cref="ProcessTransitionQueue"/> run one whole logical operation
	/// at a time inside a single coordination gate.
	/// </para>
	/// <para>
	/// Scheduling. <see cref="ScheduleTransition"/> never waits for that
	/// gate: it appends the request to the decorator's own thread-safe
	/// scheduling queue and returns. It is therefore safe to call from
	/// anywhere — from a state's <c>EnterState</c>/<c>ExitState</c>, from a
	/// callback continuation after that callback has suspended, and from
	/// work dispatched onto another thread. Queued requests move into the
	/// wrapped machine under the gate, in arrival order, and the wrapped
	/// machine decides when to drain them exactly as it does for requests
	/// handed to it directly: each request carries the
	/// <c>startProcessingIfIdle</c> intent it was accepted with, a
	/// request marked true drains as soon as the wrapped machine is
	/// idle, and one marked false waits for a later drain. The move
	/// happens on the scheduling call itself when it can take the gate
	/// non-blockingly, and otherwise at the start and end of the next
	/// logical operation — so a request accepted while an operation is
	/// in flight is picked up by that operation, and a request accepted
	/// in the last moments of an operation's final drain pass waits for
	/// the next drain opportunity. This differs from a
	/// <c>startProcessingIfIdle:true</c> request handed to the wrapped
	/// machine directly while it is idle, which the wrapped machine
	/// drains at once: the decorator always performs the move itself,
	/// under the gate, and can therefore defer that drain to the next
	/// operation boundary.
	/// </para>
	/// <para>
	/// Reentrancy. A firing verb issued from the operation's own synchronous
	/// stack at a point where the wrapped machine reports a transition in
	/// progress — the body of a state callback the operation invokes, or a
	/// state-change observer published while the transition executes — is
	/// handed straight to the wrapped machine's busy policy and does not wait
	/// for the gate. Use <see cref="ScheduleTransition"/> from a callback: it
	/// never waits for the gate, so it is the universally safe follow-up
	/// pattern, and it drains after the current transition unless that drain
	/// was suppressed. A firing verb — <see cref="Handle"/>,
	/// <see cref="TransitToImmediately"/> or
	/// <see cref="ProcessTransitionQueue"/> — issued from a state callback
	/// does not always join the operation's own stack and can instead wait on
	/// a gate that never frees, and so never complete. That is the case after
	/// the callback — or the operation — has suspended, because recognition
	/// of the operation's own stack does not survive a suspension; before the
	/// transition has started, because a transition guard and the
	/// transition-fired observer both run before the transition executes, so
	/// a firing verb issued from either joins across the gate the guarded
	/// operation holds; and inside a queue drain the decorator runs outside
	/// the recognition window — the inline drain a
	/// <see cref="ScheduleTransition"/> call runs after taking an idle gate
	/// non-blockingly, and the pre-verb and post-verb moves at the start and
	/// end of a logical operation — where a firing verb waits on the gate the
	/// drain itself holds. <see cref="ScheduleTransition"/> is safe in every
	/// one of those contexts.
	/// </para>
	/// <para>
	/// Dispatched work. Every caller that is not on the operation's own
	/// synchronous stack waits behind the gate in arrival order: a call from
	/// another thread, work dispatched from a callback onto the thread pool
	/// or onto a new thread (flowing the execution context does not change
	/// this), and a callback continuation after the callback has suspended.
	/// Such a call completes only after the operation in flight finishes.
	/// Awaiting one from the operation's own stack is a join across the gate
	/// that stack holds and deadlocks, regardless of how the waited-on call
	/// was dispatched; dispatching without joining is safe, and joining from
	/// a thread that is not executing the operation is safe.
	/// </para>
	/// <para>
	/// Reads. <see cref="IFSMStateMachine.TransitionInProgress"/>,
	/// <c>CurrentState</c>, <see cref="GetState"/> and
	/// <see cref="AllStateKeys"/> never wait for the gate: they report the
	/// wrapped machine's value at the moment of the call, so while an
	/// operation is in flight they can observe intermediate values (for
	/// example <c>TransitionInProgress</c> true, or a state already flipped
	/// mid-cascade). No cross-call atomicity is promised.
	/// <see cref="ScheduledTransitions"/> reports the requests waiting to be
	/// applied: the wrapped machine's own queued requests as of the end of
	/// the most recent logical operation, followed by the requests accepted
	/// by <see cref="ScheduleTransition"/> that have not yet moved into the
	/// wrapped machine. It never enumerates the wrapped machine's queue
	/// while a drain is in progress.
	/// </para>
	/// <para>
	/// Busy rejection. <see cref="Handle"/> and
	/// <see cref="TransitToImmediately"/> with <c>queueIfBusy: false</c>
	/// return false immediately when another logical operation holds the
	/// gate, and also when the wrapped machine itself reports busy once the
	/// gate has been acquired — a transition in progress, a queued request
	/// still waiting to drain, or a request sitting in the scheduling queue.
	/// </para>
	/// <para>
	/// Cancellation and timeout. A wait for the gate honors the context's
	/// cancellation token: a cancellation requested before the operation
	/// starts surfaces as <see cref="System.OperationCanceledException"/>
	/// and leaves the machine untouched — the canceled caller never reaches
	/// the wrapped machine. Gate waits are unbounded; no timeout is imposed.
	/// Cancellation observed mid-operation follows the wrapped machine's own
	/// policy. The gate is released on every exit path, including when the
	/// wrapped machine throws, so the decorator stays usable afterwards.
	/// </para>
	/// <para>
	/// This decorator does NOT make the individual states thread-safe.
	/// If a state's <c>EnterState</c> mutates shared data, that data needs
	/// its own synchronization.
	/// </para>
	/// </remarks>
	public class ConcurrentStateMachineDecorator<TKey, TBaseState>
		: IFSMStateMachine<TKey, TBaseState>
		where TBaseState : IFSMState
	{
		/// <summary>
		/// One queued scheduling request together with the drain intent it
		/// was accepted with, so the wrapped machine's own
		/// <c>startProcessingIfIdle</c> rule applies to it unchanged.
		/// </summary>
		private readonly struct ScheduledRequest
		{
			public readonly IFSMTransitionRequest Request;

			public readonly bool StartProcessingIfIdle;

			public ScheduledRequest(
				IFSMTransitionRequest request,
				bool startProcessingIfIdle)
			{
				Request = request;

				StartProcessingIfIdle = startProcessingIfIdle;
			}
		}

		private readonly IFSMStateMachine<TKey, TBaseState> inner;

		private readonly object lockObject;

		/// <summary>
		/// Gate held by a logical operation for its whole duration — the
		/// transition and the queue drain — so at most one operation runs.
		/// <see cref="ScheduleTransition"/> never waits for it.
		/// </summary>
		private readonly SemaphoreSlim operationGate;

		/// <summary>
		/// Requests accepted by <see cref="ScheduleTransition"/> that have
		/// not yet moved into the wrapped machine. Thread-safe and ordered by
		/// arrival; only a gate holder drains it.
		/// </summary>
		private readonly ConcurrentQueue<ScheduledRequest> schedulingQueue;

		/// <summary>
		/// Managed thread id of the synchronous extent currently executing
		/// the operation in flight. Written only by the gate holder while
		/// the gate is held.
		/// </summary>
		private int operationThread;

		/// <summary>
		/// True while the gate holder's stack is synchronously inside the
		/// operation (from just before the wrapped verb is invoked until the
		/// invocation returns, completed or suspended). A call recognized
		/// here is part of the operation's own dispatch; a continuation or
		/// dispatched work item that merely inherited the execution context
		/// is not, and waits behind the gate like any other caller.
		/// </summary>
		private bool operationActive;

		/// <summary>
		/// Between-operations snapshot of the wrapped machine's queue,
		/// refreshed at the end of each operation so
		/// <see cref="ScheduledTransitions"/> never enumerates the wrapped
		/// machine's queue while a drain is in progress.
		/// </summary>
		private List<IFSMTransitionRequest> scheduledTransitions;

		public ConcurrentStateMachineDecorator(
			IFSMStateMachine<TKey, TBaseState> inner,
			object lockObject = null)
		{
			this.inner = inner
				?? throw new ArgumentNullException(nameof(inner));

			this.lockObject = lockObject ?? new object();

			operationGate = new SemaphoreSlim(1, 1);

			schedulingQueue = new ConcurrentQueue<ScheduledRequest>();

			operationThread = 0;

			operationActive = false;

			scheduledTransitions = new List<IFSMTransitionRequest>();
		}

		#region IFSMStateMachine (non-generic)

		public bool TransitionInProgress
		{
			get
			{
				lock (lockObject)
				{
					return inner.TransitionInProgress;
				}
			}
		}

		IFSMState IFSMStateMachine.CurrentState
		{
			get
			{
				lock (lockObject)
				{
					return inner.CurrentState;
				}
			}
		}

		public ISubscribable OnCurrentStateChangeStarted =>
			inner.OnCurrentStateChangeStarted;

		public ISubscribable OnCurrentStateChangeFinished =>
			inner.OnCurrentStateChangeFinished;

		public ISubscribable OnTransitionFired =>
			inner.OnTransitionFired;

		#endregion

		#region IFSMStateMachine<TKey, TBaseState>

		public TBaseState CurrentState
		{
			get
			{
				lock (lockObject)
				{
					return inner.CurrentState;
				}
			}
		}

		#region Registry

		public TBaseState GetState(TKey key)
		{
			lock (lockObject)
			{
				return inner.GetState(key);
			}
		}

		public IEnumerable<TKey> AllStateKeys
		{
			get
			{
				lock (lockObject)
				{
					// Return a snapshot to avoid enumeration issues
					return new List<TKey>(inner.AllStateKeys);
				}
			}
		}

		#endregion

		#region Event-driven transition

		public async ValueTask<bool> Handle(
			TKey transitionKey,
			AsyncExecutionContext ctx,
			bool queueIfBusy = true,
			bool processQueueAfter = true)
		{
			// Call from the operation's own synchronous dispatch at a busy
			// point: delegate to the wrapped machine's busy policy (queues).
			// No gate wait.
			if (IsInsideTransition())
			{
				return await inner.Handle(
					transitionKey,
					ctx,
					queueIfBusy,
					processQueueAfter);
			}

			if (!await EnterOperation(ctx, queueIfBusy))
			{
				return false;
			}

			return await RunOwned(
				() => inner.Handle(
					transitionKey,
					ctx,
					queueIfBusy,
					processQueueAfter),
				ctx);
		}

		#endregion

		#region Immediate transition

		public async ValueTask<bool> TransitToImmediately(
			TKey targetStateKey,
			AsyncExecutionContext ctx,
			bool queueIfBusy = true,
			bool processQueueAfter = true)
		{
			if (IsInsideTransition())
			{
				return await inner.TransitToImmediately(
					targetStateKey,
					ctx,
					queueIfBusy,
					processQueueAfter);
			}

			if (!await EnterOperation(ctx, queueIfBusy))
			{
				return false;
			}

			return await RunOwned(
				() => inner.TransitToImmediately(
					targetStateKey,
					ctx,
					queueIfBusy,
					processQueueAfter),
				ctx);
		}

		#endregion

		#region Queue

		public IEnumerable<IFSMTransitionRequest> ScheduledTransitions
		{
			get
			{
				List<IFSMTransitionRequest> result;

				lock (lockObject)
				{
					result = new List<IFSMTransitionRequest>(
						scheduledTransitions);
				}

				// Wrapped-machine pending arrived earlier (it was moved out
				// of the scheduling queue), so it leads.
				foreach (var scheduled in schedulingQueue)
				{
					result.Add(scheduled.Request);
				}

				return result;
			}
		}

		/// <summary>
		/// Appends <paramref name="request"/> to this decorator's scheduling
		/// queue and returns without waiting for the operation gate, so the
		/// call is safe from any caller. When
		/// <paramref name="startProcessingIfIdle"/> is true and no operation
		/// holds the gate, the gate is taken non-blockingly so the queued
		/// requests move into the wrapped machine immediately; when an
		/// operation is in flight, the enqueue alone suffices and that
		/// operation moves them.
		/// </summary>
		public async ValueTask ScheduleTransition(
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx,
			bool startProcessingIfIdle = true)
		{
			if (request == null)
			{
				throw new ArgumentNullException(nameof(request));
			}

			schedulingQueue.Enqueue(
				new ScheduledRequest(request, startProcessingIfIdle));

			if (!startProcessingIfIdle)
			{
				return;
			}

			// Non-blocking only: an in-flight operation owns the gate and
			// moves the request at its start or end.
			if (!operationGate.Wait(0))
			{
				return;
			}

			try
			{
				await MoveSchedulingQueueIntoInner(ctx);
			}
			finally
			{
				CompleteOperation();
			}
		}

		public async ValueTask ProcessTransitionQueue(
			AsyncExecutionContext ctx)
		{
			if (IsInsideTransition())
			{
				await inner.ProcessTransitionQueue(ctx);

				return;
			}

			await EnterOperationWait(ctx);

			await RunOwned(
				() => inner.ProcessTransitionQueue(ctx),
				ctx);
		}

		#endregion

		#endregion

		#region Coordination

		/// <summary>
		/// True when the current stack is the operation's own synchronous
		/// dispatch at a point where the wrapped machine reports a
		/// transition in progress. Recognition does not flow through the
		/// execution context: a dispatched work item or a suspended
		/// callback's continuation is not inside the operation's dispatch,
		/// and waits behind the gate.
		/// </summary>
		private bool IsInsideTransition()
		{
			return Volatile.Read(ref operationActive) &&
				Environment.CurrentManagedThreadId ==
					Volatile.Read(ref operationThread) &&
				inner.TransitionInProgress;
		}

		/// <summary>
		/// Acquires the operation gate. With <paramref name="queueIfBusy"/>
		/// false the attempt is non-blocking and returns false when another
		/// operation is in flight; otherwise the call waits, honoring the
		/// context's cancellation token.
		/// </summary>
		private async ValueTask<bool> EnterOperation(
			AsyncExecutionContext ctx,
			bool queueIfBusy)
		{
			if (!queueIfBusy)
			{
				return operationGate.Wait(0);
			}

			await EnterOperationWait(ctx);

			return true;
		}

		/// <summary>
		/// Acquires the operation gate, waiting for the operation in flight
		/// and honoring the context's cancellation token.
		/// </summary>
		private async ValueTask EnterOperationWait(AsyncExecutionContext ctx)
		{
			var cancellationToken = ctx != null
				? ctx.CancellationToken
				: CancellationToken.None;

			await operationGate.WaitAsync(cancellationToken);
		}

		/// <summary>
		/// Runs <paramref name="operation"/> as the logical operation in
		/// flight and releases the gate on every exit path. The recognition
		/// window wraps only the synchronous dispatch extent of
		/// <paramref name="operation"/>: it opens just before the invocation
		/// and closes the moment that invocation returns, completed or
		/// suspended, so a suspended operation's continuations and anything
		/// dispatched from it wait behind the gate, and no throw from the
		/// surrounding moves can leave a stale recognition. Queued scheduling
		/// requests move into the wrapped machine before and after the verb,
		/// under the gate but OUTSIDE the recognition window — a scheduling
		/// move is not the operation's own dispatch at a busy point, so a
		/// caller arriving during a move's suspension is serialized like any
		/// other caller rather than delegated.
		/// </summary>
		private async ValueTask<bool> RunOwned(
			Func<ValueTask<bool>> operation,
			AsyncExecutionContext ctx)
		{
			try
			{
				await MoveSchedulingQueueIntoInner(ctx);

				Volatile.Write(
					ref operationThread,
					Environment.CurrentManagedThreadId);

				Volatile.Write(ref operationActive, true);

				ValueTask<bool> pending;

				try
				{
					pending = operation();
				}
				finally
				{
					Volatile.Write(ref operationActive, false);
				}

				var result = await pending;

				await MoveSchedulingQueueIntoInner(ctx);

				return result;
			}
			finally
			{
				CompleteOperation();
			}
		}

		/// <summary>
		/// Runs <paramref name="operation"/> as the logical operation in
		/// flight and releases the gate on every exit path. The recognition
		/// window wraps only the synchronous dispatch extent of
		/// <paramref name="operation"/>: it opens just before the invocation
		/// and closes the moment that invocation returns, completed or
		/// suspended, so a suspended operation's continuations and anything
		/// dispatched from it wait behind the gate, and no throw from the
		/// surrounding moves can leave a stale recognition. Queued scheduling
		/// requests move into the wrapped machine before and after the verb,
		/// under the gate but OUTSIDE the recognition window — a scheduling
		/// move is not the operation's own dispatch at a busy point, so a
		/// caller arriving during a move's suspension is serialized like any
		/// other caller rather than delegated.
		/// </summary>
		private async ValueTask RunOwned(
			Func<ValueTask> operation,
			AsyncExecutionContext ctx)
		{
			try
			{
				await MoveSchedulingQueueIntoInner(ctx);

				Volatile.Write(
					ref operationThread,
					Environment.CurrentManagedThreadId);

				Volatile.Write(ref operationActive, true);

				ValueTask pending;

				try
				{
					pending = operation();
				}
				finally
				{
					Volatile.Write(ref operationActive, false);
				}

				await pending;

				await MoveSchedulingQueueIntoInner(ctx);
			}
			finally
			{
				CompleteOperation();
			}
		}

		/// <summary>
		/// Moves every queued scheduling request into the wrapped machine in
		/// arrival order, each with the drain intent it was accepted with, so
		/// the wrapped machine's own <c>startProcessingIfIdle</c> rule
		/// decides whether a drain runs. No separate drain path is opened:
		/// every drain is the wrapped machine's, taken under the gate. The
		/// caller holds the gate. A request the wrapped machine rejects is
		/// not enqueued there, mirroring the wrapped machine's own
		/// scheduling contract; requests behind it stay queued for a later
		/// turn.
		/// </summary>
		private async ValueTask MoveSchedulingQueueIntoInner(
			AsyncExecutionContext ctx)
		{
			while (schedulingQueue.TryDequeue(out var scheduled))
			{
				await inner.ScheduleTransition(
					scheduled.Request,
					ctx,
					scheduled.StartProcessingIfIdle);
			}
		}

		/// <summary>
		/// Refreshes the scheduling snapshot and releases the gate. The
		/// snapshot read is best-effort and never surfaces as an operation
		/// failure.
		/// </summary>
		private void CompleteOperation()
		{
			try
			{
				var snapshot = new List<IFSMTransitionRequest>(
					inner.ScheduledTransitions);

				lock (lockObject)
				{
					scheduledTransitions = snapshot;
				}
			}
			catch
			{
				// Snapshot maintenance must never mask the operation's
				// outcome.
			}
			finally
			{
				operationGate.Release();
			}
		}

		#endregion
	}
}
