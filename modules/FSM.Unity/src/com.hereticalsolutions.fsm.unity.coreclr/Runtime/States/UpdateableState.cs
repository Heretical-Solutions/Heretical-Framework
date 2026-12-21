using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.FSM.Unity
{
	/// <summary>
	/// An <see cref="IFSMState"/> that receives Update() ticks while active.
	/// Requires an <see cref="IStateMachineUpdater"/> service to call
	/// <see cref="Update"/> on the active state each frame.
	/// </summary>
	public abstract class UpdateableState
		: IFSMState
	{
		/// <summary>
		/// Called each frame while this state is active.
		/// </summary>
		/// <param name="deltaTime">
		/// Time since last frame. Passed as a parameter for testability
		/// (not relying on <see cref="UnityEngine.Time.deltaTime"/> directly).
		/// </param>
		public abstract void Update(float deltaTime);

		#region IFSMState

		public virtual IFSMStateMachine ChildMachine => null;

		public virtual ValueTask EnterState(
			IFSMState previousState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			return default;
		}

		public virtual ValueTask ExitState(
			IFSMState nextState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			return default;
		}

		#endregion
	}
}
