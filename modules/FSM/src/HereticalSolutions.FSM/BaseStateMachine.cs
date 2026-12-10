using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Delegates;
using HereticalSolutions.Logging;

namespace HereticalSolutions.FSM
{
	/// <summary>
	/// Core state machine implementation. Generic over key type and state type.
	/// NOT thread-safe — use <c>ConcurrentStateMachineDecorator</c> for
	/// concurrent access.
	/// </summary>
	/// <typeparam name="TKey">
	/// The key type for states and transitions. Use <see cref="Type"/> for
	/// compile-time-known FSMs, or <see cref="string"/> for runtime-built FSMs.
	/// </typeparam>
	/// <typeparam name="TBaseState">
	/// The base state type. Must implement <see cref="IFSMState"/>.
	/// </typeparam>
	public class BaseStateMachine<TKey, TBaseState>
		: IFSMStateMachine<TKey, TBaseState>
		where TBaseState : IFSMState
	{
		protected readonly Dictionary<TKey, TBaseState> states;

		protected readonly Dictionary<TKey, IFSMTransition<TKey>> transitions;

		/// <summary>
		/// Maps FromStateKey to the list of transition IDs that originate
		/// from that state. Built once at construction.
		/// </summary>
		protected readonly Dictionary<TKey, List<TKey>> transitionsByFromState;

		protected readonly IFSMTransitionController<TBaseState> transitionController;

		protected readonly Queue<TransitionRequest> transitionQueue;

		protected readonly Stack<TransitionRequest> requestPool;

		protected readonly ISubscribable onCurrentStateChangeStarted;

		protected readonly ISubscribable onCurrentStateChangeFinished;

		protected readonly ISubscribable onTransitionFired;

		protected readonly ILogger logger;

		/// <summary>
		/// Factory delegate for creating new transition requests when the
		/// pool is empty. Injected via constructor.
		/// </summary>
		protected readonly Func<TransitionRequest> requestFactory;

		protected TBaseState currentState;

		/// <summary>
		/// Key of the current state. Assigned inside PerformTransition at the
		/// exact same point currentState is assigned, so the two can never
		/// diverge — even if a state's EnterState throws.
		/// </summary>
		protected TKey currentStateKey;

		protected bool transitionInProgress;

		/// <summary>
		/// True while ProcessTransitionQueue is draining the queue. Distinct
		/// from transitionInProgress (which tracks a single transition) so that
		/// the drain loop is atomic: Handle/TransitToImmediately see the machine
		/// as busy for the entire drain, and a queued item's async guard
		/// evaluation cannot open a re-entrancy window.
		/// </summary>
		protected bool queueProcessing;

		public BaseStateMachine(
			Dictionary<TKey, TBaseState> states,
			Dictionary<TKey, IFSMTransition<TKey>> transitions,
			IFSMTransitionController<TBaseState> transitionController,
			ISubscribable onCurrentStateChangeStarted,
			ISubscribable onCurrentStateChangeFinished,
			ISubscribable onTransitionFired,
			TKey initialStateKey,
			Func<TransitionRequest> requestFactory,
			ILogger logger = null)
		{
			this.states = states;

			this.transitions = transitions;

			this.transitionController = transitionController;

			this.onCurrentStateChangeStarted = onCurrentStateChangeStarted;

			this.onCurrentStateChangeFinished = onCurrentStateChangeFinished;

			this.onTransitionFired = onTransitionFired;

			this.requestFactory = requestFactory
				?? throw new ArgumentNullException(nameof(requestFactory));

			this.logger = logger;

			transitionQueue = new Queue<TransitionRequest>();

			requestPool = new Stack<TransitionRequest>();

			// Build the FromStateKey -> transition IDs index
			transitionsByFromState = new Dictionary<TKey, List<TKey>>();

			foreach (var kvp in transitions)
			{
				var transition = kvp.Value;

				if (!transitionsByFromState.TryGetValue(
					transition.FromStateKey,
					out var list))
				{
					list = new List<TKey>();

					transitionsByFromState[transition.FromStateKey] = list;
				}

				list.Add(transition.TransitionID);
			}

			// Set initial state
			if (!states.TryGetValue(initialStateKey, out currentState))
			{
				throw new ArgumentException(
					FormatMessage(
						$"INITIAL STATE '{initialStateKey}' NOT FOUND IN STATE REGISTRY"));
			}

			currentStateKey = initialStateKey;

			transitionInProgress = false;

			queueProcessing = false;
		}

		#region IFSMStateMachine (non-generic)

		public bool TransitionInProgress => transitionInProgress;

		IFSMState IFSMStateMachine.CurrentState => currentState;

		public ISubscribable OnCurrentStateChangeStarted =>
			onCurrentStateChangeStarted;

		public ISubscribable OnCurrentStateChangeFinished =>
			onCurrentStateChangeFinished;

		public ISubscribable OnTransitionFired => onTransitionFired;

		#endregion

		#region IFSMStateMachine<TKey, TBaseState>

		public TBaseState CurrentState => currentState;

		#region Registry

		public TBaseState GetState(TKey key)
		{
			if (!states.TryGetValue(key, out var result))
			{
				throw new ArgumentException(
					FormatMessage(
						$"STATE '{key}' NOT FOUND"));
			}

			return result;
		}

		public IEnumerable<TKey> AllStateKeys => states.Keys;

		#endregion

		#region Event-driven transition

		public async ValueTask<bool> Handle(
			TKey transitionKey,
			AsyncExecutionContext ctx,
			bool queueIfBusy = true,
			bool processQueueAfter = true)
		{
			if (transitionInProgress || queueProcessing || transitionQueue.Count != 0)
			{
				if (!queueIfBusy)
				{
					return false;
				}

				var request = PopRequest();

				request.IsEventTransition = true;
				request.TransitionKey = transitionKey;
				request.AsyncContext = ctx;

				await ScheduleTransition(
					request,
					ctx);

				return true;
			}

			if (!transitions.TryGetValue(
				transitionKey,
				out var transition))
			{
				throw new ArgumentException(
					FormatMessage(
						$"TRANSITION '{transitionKey}' NOT FOUND"));
			}

			// Validate current state matches FromStateKey (O(1) via cached key)
			if (!EqualityComparer<TKey>.Default.Equals(
				currentStateKey,
				transition.FromStateKey))
			{
				logger?.Prepare(
						GetType(),
						ESeverity.WARNING)
					.Log(
						$"TRANSITION '{transitionKey}' REQUIRES STATE '{transition.FromStateKey}' BUT CURRENT STATE IS '{currentStateKey}'");

				return false;
			}

			// Evaluate guard
			if (transition.Guard != null)
			{
				var toState = GetState(transition.ToStateKey);

				bool guardResult = await transition.Guard(
					transition,
					currentState,
					toState,
					ctx);

				if (!guardResult)
				{
					return false;
				}
			}

			// Publish transition fired
			var transitionPublisher = onTransitionFired
				as IPublisherSingleArg<IFSMTransition<TKey>>;

			transitionPublisher?.Publish(transition);

			var previousState = currentState;
			var newState = GetState(transition.ToStateKey);

			await PerformTransition(
				previousState,
				newState,
				transition.ToStateKey,
				null,
				transition.Order,
				ctx);

			if (processQueueAfter)
			{
				await ProcessTransitionQueue(ctx);
			}

			return true;
		}

		#endregion

		#region Immediate transition

		public async ValueTask<bool> TransitToImmediately(
			TKey targetStateKey,
			AsyncExecutionContext ctx,
			bool queueIfBusy = true,
			bool processQueueAfter = true)
		{
			if (transitionInProgress || queueProcessing || transitionQueue.Count != 0)
			{
				if (!queueIfBusy)
				{
					return false;
				}

				var request = PopRequest();

				request.IsEventTransition = false;
				request.TargetStateKey = targetStateKey;
				request.AsyncContext = ctx;

				await ScheduleTransition(
					request,
					ctx);

				return true;
			}

			if (!states.TryGetValue(
				targetStateKey,
				out var newState))
			{
				throw new ArgumentException(
					FormatMessage(
						$"STATE '{targetStateKey}' NOT FOUND"));
			}

			var previousState = currentState;

			await PerformTransition(
				previousState,
				newState,
				targetStateKey,
				null,
				ETransitionOrder.EXIT_THEN_ENTER,
				ctx);

			if (processQueueAfter)
			{
				await ProcessTransitionQueue(ctx);
			}

			return true;
		}

		#endregion

		#region Queue

		public IEnumerable<IFSMTransitionRequest> ScheduledTransitions
		{
			get
			{
				// Return a snapshot copy to avoid enumeration issues
				return new List<IFSMTransitionRequest>(transitionQueue);
			}
		}

		public async ValueTask ScheduleTransition(
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx,
			bool startProcessingIfIdle = true)
		{
			if (request.TransitionState != ETransitionState.UNINITIALISED)
			{
				throw new InvalidOperationException(
					FormatMessage(
						$"TRANSITION REQUEST ALREADY SCHEDULED (STATE: {request.TransitionState})"));
			}

			if (!(request is TransitionRequest concreteRequest))
			{
				throw new ArgumentException(
					FormatMessage(
						$"REQUEST MUST BE OF TYPE {nameof(TransitionRequest)}"));
			}

			transitionQueue.Enqueue(concreteRequest);

			request.TransitionState = ETransitionState.QUEUED;

			if (startProcessingIfIdle && !transitionInProgress && !queueProcessing)
			{
				await ProcessTransitionQueue(ctx);
			}
		}

		public async ValueTask ProcessTransitionQueue(AsyncExecutionContext ctx)
		{
			if (transitionInProgress || queueProcessing)
			{
				return;
			}

			if (transitionQueue.Count == 0)
			{
				return;
			}

			// Mark the drain as in-progress for the ENTIRE loop. Individual
			// PerformTransition calls toggle transitionInProgress per item,
			// but queueProcessing stays true so the machine never appears
			// idle between queued items (closes the re-entrancy window that
			// async guard evaluation would otherwise open).
			queueProcessing = true;

			try
			{
				while (transitionQueue.Count != 0)
				{
					var request = transitionQueue.Dequeue();

					if (request.IsEventTransition)
					{
						TKey transitionKey = (TKey)request.TransitionKey;

						if (!transitions.TryGetValue(
							transitionKey,
							out var transition))
						{
							RecycleRequest(request);

							throw new ArgumentException(
								FormatMessage(
									$"TRANSITION '{transitionKey}' NOT FOUND"));
						}

						// Validate current state matches FromStateKey (O(1))
						if (!EqualityComparer<TKey>.Default.Equals(
							currentStateKey,
							transition.FromStateKey))
						{
							logger?.Prepare(
									GetType(),
									ESeverity.VERBOSE)
								.Log(
									$"QUEUED TRANSITION '{transitionKey}' VETOED: CURRENT STATE '{currentStateKey}' != REQUIRED '{transition.FromStateKey}'");

							request.TransitionState = ETransitionState.ABORTED;

							RecycleRequest(request);

							continue;
						}

						// Evaluate guard at dequeue time
						if (transition.Guard != null)
						{
							var toState = GetState(transition.ToStateKey);

							bool guardResult = await transition.Guard(
								transition,
								currentState,
								toState,
								ctx);

							if (!guardResult)
							{
								request.TransitionState = ETransitionState.ABORTED;

								RecycleRequest(request);

								continue;
							}
						}

						// Publish transition fired
						var transitionPublisher = onTransitionFired
							as IPublisherSingleArg<IFSMTransition<TKey>>;

						transitionPublisher?.Publish(transition);

						var previousState = currentState;
						var newState = GetState(transition.ToStateKey);

						await PerformTransition(
							previousState,
							newState,
							transition.ToStateKey,
							request,
							transition.Order,
							ctx);

						RecycleRequest(request);
					}
					else
					{
						TKey targetStateKey = (TKey)request.TargetStateKey;

						if (!states.TryGetValue(
							targetStateKey,
							out var newState))
						{
							RecycleRequest(request);

							throw new ArgumentException(
								FormatMessage(
									$"STATE '{targetStateKey}' NOT FOUND"));
						}

						var previousState = currentState;

						await PerformTransition(
							previousState,
							newState,
							targetStateKey,
							request,
							ETransitionOrder.EXIT_THEN_ENTER,
							ctx);

						RecycleRequest(request);
					}
				}
			}
			finally
			{
				queueProcessing = false;
			}
		}

		#endregion

		#endregion

		#region Request pooling

		/// <summary>
		/// Pops a transition request from the internal pool.
		/// The request is reset to defaults.
		/// </summary>
		public TransitionRequest PopRequest()
		{
			TransitionRequest request;

			if (requestPool.Count > 0)
			{
				request = requestPool.Pop();

				request.Reset();
			}
			else
			{
				request = CreateRequest();
			}

			return request;
		}

		/// <summary>
		/// Returns a transition request to the internal pool.
		/// </summary>
		public void RecycleRequest(TransitionRequest request)
		{
			request.Reset();

			requestPool.Push(request);
		}

		#endregion

		#region Transition execution

		/// <summary>
		/// Executes a single transition. currentState and currentStateKey are
		/// assigned together inside the ordering methods, at the exact moment
		/// the state changes — so they can never diverge, even on exceptions.
		/// </summary>
		protected async ValueTask PerformTransition(
			TBaseState previousState,
			TBaseState newState,
			TKey newStateKey,
			TransitionRequest request,
			ETransitionOrder order,
			AsyncExecutionContext ctx)
		{
			transitionInProgress = true;

			if (request != null)
			{
				request.TransitionState = ETransitionState.IN_PROGRESS;
			}

			// Publish state change started
			var startPublisher = onCurrentStateChangeStarted
				as IPublisherTwoArgs<TBaseState, TBaseState>;

			startPublisher?.Publish(previousState, newState);

			try
			{
				switch (order)
				{
					case ETransitionOrder.EXIT_THEN_ENTER:
						await PerformExitThenEnter(
							previousState,
							newState,
							newStateKey,
							request,
							ctx);
						break;

					case ETransitionOrder.ENTER_THEN_EXIT:
						await PerformEnterThenExit(
							previousState,
							newState,
							newStateKey,
							request,
							ctx);
						break;

					case ETransitionOrder.PARALLEL:
						await PerformParallel(
							previousState,
							newState,
							newStateKey,
							request,
							ctx);
						break;
				}
			}
			catch
			{
				if (request != null)
				{
					request.TransitionState = ETransitionState.ABORTED;
				}

				transitionInProgress = false;

				throw;
			}

			// Publish state change finished
			var finishPublisher = onCurrentStateChangeFinished
				as IPublisherTwoArgs<TBaseState, TBaseState>;

			finishPublisher?.Publish(previousState, newState);

			if (request != null)
			{
				request.TransitionState = ETransitionState.COMPLETED;
			}

			transitionInProgress = false;
		}

		private async ValueTask PerformExitThenEnter(
			TBaseState previousState,
			TBaseState newState,
			TKey newStateKey,
			TransitionRequest request,
			AsyncExecutionContext ctx)
		{
			// Exit previous state
			await transitionController.ExitState(
				previousState,
				newState,
				request,
				ctx);

			// Exit child machine if present
			if (previousState.ChildMachine?.CurrentState != null)
			{
				await ExitChildMachine(
					previousState.ChildMachine,
					ctx);
			}

			// State and key flip together — atomic from the caller's view
			currentState = newState;
			currentStateKey = newStateKey;

			// Enter new state
			await transitionController.EnterState(
				newState,
				previousState,
				request,
				ctx);

			// Enter child machine if present
			if (newState.ChildMachine != null)
			{
				await EnterChildMachine(
					newState.ChildMachine,
					ctx);
			}
		}

		private async ValueTask PerformEnterThenExit(
			TBaseState previousState,
			TBaseState newState,
			TKey newStateKey,
			TransitionRequest request,
			AsyncExecutionContext ctx)
		{
			// Enter new state first
			await transitionController.EnterState(
				newState,
				previousState,
				request,
				ctx);

			// Enter child machine if present
			if (newState.ChildMachine != null)
			{
				await EnterChildMachine(
					newState.ChildMachine,
					ctx);
			}

			// Exit previous state
			await transitionController.ExitState(
				previousState,
				newState,
				request,
				ctx);

			// Exit child machine if present
			if (previousState.ChildMachine?.CurrentState != null)
			{
				await ExitChildMachine(
					previousState.ChildMachine,
					ctx);
			}

			// State and key flip together
			currentState = newState;
			currentStateKey = newStateKey;
		}

		private async ValueTask PerformParallel(
			TBaseState previousState,
			TBaseState newState,
			TKey newStateKey,
			TransitionRequest request,
			AsyncExecutionContext ctx)
		{
			var exitTask = transitionController.ExitState(
				previousState,
				newState,
				request,
				ctx);

			var enterTask = transitionController.EnterState(
				newState,
				previousState,
				request,
				ctx);

			await Task.WhenAll(
				exitTask.AsTask(),
				enterTask.AsTask());

			// Handle child machines after both complete
			if (previousState.ChildMachine?.CurrentState != null)
			{
				await ExitChildMachine(
					previousState.ChildMachine,
					ctx);
			}

			if (newState.ChildMachine != null)
			{
				await EnterChildMachine(
					newState.ChildMachine,
					ctx);
			}

			// State and key flip together
			currentState = newState;
			currentStateKey = newStateKey;
		}

		#endregion

		#region Child machine cascade

		private async ValueTask EnterChildMachine(
			IFSMStateMachine childMachine,
			AsyncExecutionContext ctx)
		{
			// The child machine's initial state is set at construction.
			// Entering it means calling EnterState on its current state.
			if (childMachine.CurrentState != null)
			{
				await childMachine.CurrentState.EnterState(
					null,
					null,
					ctx);
			}
		}

		private async ValueTask ExitChildMachine(
			IFSMStateMachine childMachine,
			AsyncExecutionContext ctx)
		{
			if (childMachine.CurrentState != null)
			{
				await childMachine.CurrentState.ExitState(
					null,
					null,
					ctx);
			}
		}

		#endregion

		#region Helpers

		protected string FormatMessage(string message)
		{
			if (logger != null)
			{
				return logger.TryFormatException(GetType(), message);
			}

			return $"[{GetType().Name}] {message}";
		}

		/// <summary>
		/// Creates a new transition request using the injected factory.
		/// </summary>
		protected TransitionRequest CreateRequest()
		{
			return requestFactory();
		}

		#endregion
	}
}
