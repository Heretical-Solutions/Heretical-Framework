using HereticalSolutions.Delegates;

namespace HereticalSolutions.FSM
{
	/// <summary>
	/// Non-generic base interface for state machines. Exists so that
	/// <see cref="IFSMState.ChildMachine"/> can reference a child machine
	/// without knowing its key and state types.
	/// </summary>
	public interface IFSMStateMachine
	{
		/// <summary>
		/// Whether a transition is currently in progress.
		/// </summary>
		bool TransitionInProgress { get; }

		/// <summary>
		/// The current state. Null if the machine has not been started.
		/// </summary>
		IFSMState CurrentState { get; }

		/// <summary>
		/// Published when a state change begins, before the previous
		/// state's ExitState is called. Subscribers receive
		/// (previousState, nextState) as arguments.
		/// </summary>
		ISubscribable OnCurrentStateChangeStarted { get; }

		/// <summary>
		/// Published when a state change completes, after the next
		/// state's EnterState has finished. Subscribers receive
		/// (previousState, nextState) as arguments.
		/// </summary>
		ISubscribable OnCurrentStateChangeFinished { get; }

		/// <summary>
		/// Published when a transition event is fired (via Handle).
		/// Subscribers receive the transition as an argument.
		/// Not fired for immediate transitions.
		/// </summary>
		ISubscribable OnTransitionFired { get; }
	}
}
