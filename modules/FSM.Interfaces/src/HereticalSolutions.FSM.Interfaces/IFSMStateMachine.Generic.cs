using System.Collections.Generic;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.FSM
{
	/// <summary>
	/// A finite state machine with generic-keyed states and transitions.
	/// </summary>
	/// <typeparam name="TKey">
	/// The key type for states and transitions. Use <see cref="System.Type"/>
	/// for compile-time-known FSMs, or <see cref="string"/> for runtime-built
	/// FSMs (networking protocols, serialized graphs, flow pipelines).
	/// </typeparam>
	/// <typeparam name="TBaseState">
	/// The base state type. Must implement <see cref="IFSMState"/>.
	/// </typeparam>
	public interface IFSMStateMachine<TKey, TBaseState>
		: IFSMStateMachine
		where TBaseState : IFSMState
	{
		/// <summary>
		/// The current state, strongly typed.
		/// </summary>
		new TBaseState CurrentState { get; }

		#region Registry

		/// <summary>
		/// Gets a registered state by its key.
		/// </summary>
		/// <param name="key">The state's key.</param>
		/// <returns>The state instance.</returns>
		/// <exception cref="System.ArgumentException">
		/// Thrown if no state is registered with the given key.
		/// </exception>
		TBaseState GetState(TKey key);

		/// <summary>
		/// All registered state keys.
		/// </summary>
		IEnumerable<TKey> AllStateKeys { get; }

		#endregion

		#region Event-driven transition

		/// <summary>
		/// Fires a registered transition by its key. The transition's
		/// FromStateKey must match the current state's key, and the
		/// transition's guard (if any) must return true.
		/// </summary>
		/// <param name="transitionKey">The transition's key.</param>
		/// <param name="ctx">Async execution context.</param>
		/// <param name="queueIfBusy">
		/// If true and a transition is in progress, the request is queued.
		/// If false and a transition is in progress, returns false.
		/// </param>
		/// <param name="processQueueAfter">
		/// If true, the queue is processed after this transition completes.
		/// </param>
		/// <returns>
		/// True if the transition was accepted (executed or queued).
		/// False if rejected (busy and queueIfBusy is false, or guard vetoed).
		/// </returns>
		ValueTask<bool> Handle(
			TKey transitionKey,
			AsyncExecutionContext ctx,
			bool queueIfBusy = true,
			bool processQueueAfter = true);

		#endregion

		#region Immediate transition

		/// <summary>
		/// Transitions directly to the specified state, bypassing the
		/// transition registry. No FromStateKey validation is performed.
		/// </summary>
		/// <param name="targetStateKey">The target state's key.</param>
		/// <param name="ctx">Async execution context.</param>
		/// <param name="queueIfBusy">
		/// If true and a transition is in progress, the request is queued.
		/// If false and a transition is in progress, returns false.
		/// </param>
		/// <param name="processQueueAfter">
		/// If true, the queue is processed after this transition completes.
		/// </param>
		/// <returns>
		/// True if the transition was accepted (executed or queued).
		/// False if rejected (busy and queueIfBusy is false).
		/// </returns>
		ValueTask<bool> TransitToImmediately(
			TKey targetStateKey,
			AsyncExecutionContext ctx,
			bool queueIfBusy = true,
			bool processQueueAfter = true);

		#endregion

		#region Queue

		/// <summary>
		/// Currently scheduled (queued) transition requests.
		/// Returns a snapshot copy to avoid enumeration issues.
		/// </summary>
		IEnumerable<IFSMTransitionRequest> ScheduledTransitions { get; }

		/// <summary>
		/// Manually schedules a transition request. The request must be in
		/// <see cref="ETransitionState.UNINITIALISED"/> state.
		/// </summary>
		/// <param name="request">The transition request to schedule.</param>
		/// <param name="ctx">Async execution context.</param>
		/// <param name="startProcessingIfIdle">
		/// If true and no transition is in progress, the queue is processed
		/// immediately.
		/// </param>
		ValueTask ScheduleTransition(
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx,
			bool startProcessingIfIdle = true);

		/// <summary>
		/// Processes the transition queue. Dequeues and executes requests
		/// one at a time until the queue is empty. Guard evaluation happens
		/// at dequeue time, not enqueue time.
		/// </summary>
		/// <param name="ctx">Async execution context.</param>
		ValueTask ProcessTransitionQueue(AsyncExecutionContext ctx);

		#endregion
	}
}
