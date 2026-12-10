using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.FSM
{
	/// <summary>
	/// A single state in a finite state machine.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Implementations must be re-entrant: the same state instance can be
	/// entered and exited multiple times over the machine's lifetime.
	/// Each call to <see cref="EnterState"/> executes the method body fresh;
	/// there is no result caching.
	/// </para>
	/// <para>
	/// For synchronous states, return <c>default</c> to avoid allocation.
	/// </para>
	/// </remarks>
	public interface IFSMState
	{
		/// <summary>
		/// Optional child state machine for shallow hierarchical FSM.
		/// Null if this state has no children.
		/// When the parent state is entered, the child's initial state is
		/// entered after the parent's EnterState completes. When the parent
		/// state is exited, the child's current state is exited before the
		/// parent's ExitState begins.
		/// </summary>
		IFSMStateMachine ChildMachine { get; }

		/// <summary>
		/// Called when the machine enters this state.
		/// </summary>
		/// <param name="previousState">
		/// The state being exited. Null if this is the initial state.
		/// </param>
		/// <param name="request">
		/// The transition request carrying progress, callbacks, and async
		/// context. Null for direct transitions without a request object.
		/// </param>
		/// <param name="ctx">
		/// Async execution context with cancellation token, progress, and
		/// logger.
		/// </param>
		ValueTask EnterState(
			IFSMState previousState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx);

		/// <summary>
		/// Called when the machine exits this state.
		/// </summary>
		/// <param name="nextState">
		/// The state being entered. Null if the machine is shutting down.
		/// </param>
		/// <param name="request">
		/// The transition request. Null for direct transitions without a
		/// request object.
		/// </param>
		/// <param name="ctx">
		/// Async execution context with cancellation token, progress, and
		/// logger.
		/// </param>
		ValueTask ExitState(
			IFSMState nextState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx);
	}
}
