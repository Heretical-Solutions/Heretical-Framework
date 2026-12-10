using System;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Delegates;

namespace HereticalSolutions.FSM
{
	/// <summary>
	/// Concrete implementation of <see cref="IFSMTransitionRequest"/>.
	/// Pooled and reused by the state machine. Not thread-safe on its own;
	/// the owning machine synchronizes access.
	/// </summary>
	/// <remarks>
	/// Internally stores either a transition key (for event-based transitions)
	/// or a target state key (for immediate transitions). The machine
	/// distinguishes which is set. Both are stored as <see cref="object"/>
	/// to avoid the request needing to know the key type.
	/// </remarks>
	public class TransitionRequest
		: IFSMTransitionRequest
	{
		/// <summary>
		/// The transition key, if this is an event-based transition.
		/// Null if this is an immediate transition.
		/// </summary>
		public object TransitionKey { get; set; }

		/// <summary>
		/// The target state key, if this is an immediate transition.
		/// Null if this is an event-based transition.
		/// </summary>
		public object TargetStateKey { get; set; }

		/// <summary>
		/// Whether this request represents an event-based transition
		/// (true) or an immediate transition (false).
		/// </summary>
		public bool IsEventTransition { get; set; }

		private ETransitionState transitionState;

		private IProgress<STransitionProgress> progress;

		private readonly ISubscribable onPreviousStateExited;

		private readonly ISubscribable onNextStateEntered;

		private AsyncExecutionContext asyncContext;

		public TransitionRequest(
			ISubscribable onPreviousStateExited,
			ISubscribable onNextStateEntered)
		{
			this.onPreviousStateExited = onPreviousStateExited;

			this.onNextStateEntered = onNextStateEntered;

			Reset();
		}

		#region IFSMTransitionRequest

		public ETransitionState TransitionState
		{
			get => transitionState;
			set => transitionState = value;
		}

		public IProgress<STransitionProgress> Progress
		{
			get => progress;
			set => progress = value;
		}

		public ISubscribable OnPreviousStateExited => onPreviousStateExited;

		public ISubscribable OnNextStateEntered => onNextStateEntered;

		public AsyncExecutionContext AsyncContext
		{
			get => asyncContext;
			set => asyncContext = value;
		}

		#endregion

		/// <summary>
		/// Resets the request to its initial state for pool recycling.
		/// Unsubscribes all callbacks, clears progress and context.
		/// </summary>
		public void Reset()
		{
			transitionState = ETransitionState.UNINITIALISED;

			progress = null;

			asyncContext = default;

			TransitionKey = null;

			TargetStateKey = null;

			IsEventTransition = false;

			onPreviousStateExited?.UnsubscribeAll();

			onNextStateEntered?.UnsubscribeAll();
		}
	}
}
