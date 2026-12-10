using System;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Delegates;

namespace HereticalSolutions.FSM
{
	/// <summary>
	/// A request to perform a state transition. Carries progress reporting,
	/// lifecycle callbacks, and async context.
	/// </summary>
	/// <remarks>
	/// A single interface covers both event-based and immediate transitions.
	/// The concrete implementation stores the transition key or target state
	/// key internally; the interface doesn't distinguish.
	/// </remarks>
	public interface IFSMTransitionRequest
	{
		/// <summary>
		/// Current lifecycle state of this request.
		/// </summary>
		ETransitionState TransitionState { get; set; }

		/// <summary>
		/// Structured progress reporting for this transition.
		/// Set by the consumer before scheduling; used by the transition
		/// controller to report progress during exit/enter.
		/// </summary>
		IProgress<STransitionProgress> Progress { get; set; }

		/// <summary>
		/// Published after the previous state's ExitState completes.
		/// Subscribers receive the exited state as an argument.
		/// </summary>
		ISubscribable OnPreviousStateExited { get; }

		/// <summary>
		/// Published after the next state's EnterState completes.
		/// Subscribers receive the entered state as an argument.
		/// </summary>
		ISubscribable OnNextStateEntered { get; }

		/// <summary>
		/// Async execution context for this transition. Set by the machine
		/// when the transition starts. Carries cancellation token, progress,
		/// and logger.
		/// </summary>
		AsyncExecutionContext AsyncContext { get; set; }
	}
}
