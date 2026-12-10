using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.FSM
{
	/// <summary>
	/// Pluggable controller that executes the actual enter/exit logic
	/// during a state transition.
	/// </summary>
	/// <typeparam name="TBaseState">
	/// The base state type. Must implement <see cref="IFSMState"/>.
	/// </typeparam>
	public interface IFSMTransitionController<TBaseState>
		where TBaseState : IFSMState
	{
		/// <summary>
		/// Enters the specified state.
		/// </summary>
		/// <param name="state">The state to enter.</param>
		/// <param name="previousState">The state being exited (null if initial).</param>
		/// <param name="request">The transition request (may be null).</param>
		/// <param name="ctx">Async execution context.</param>
		ValueTask EnterState(
			TBaseState state,
			IFSMState previousState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx);

		/// <summary>
		/// Exits the specified state.
		/// </summary>
		/// <param name="state">The state to exit.</param>
		/// <param name="nextState">The state being entered (null if shutting down).</param>
		/// <param name="request">The transition request (may be null).</param>
		/// <param name="ctx">Async execution context.</param>
		ValueTask ExitState(
			TBaseState state,
			IFSMState nextState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx);
	}
}
