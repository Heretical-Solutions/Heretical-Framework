using System.Collections;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

using UnityEngine;

namespace HereticalSolutions.FSM.Unity
{
	/// <summary>
	/// An <see cref="IFSMState"/> that runs a coroutine while active.
	/// The coroutine is started on enter and stopped on exit.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Requires a <see cref="MonoBehaviour"/> host to start/stop coroutines.
	/// Passed via constructor.
	/// </para>
	/// <para>
	/// If the coroutine finishes before <see cref="ExitState"/> is called,
	/// <see cref="ExitState"/> is a no-op. Unity's
	/// <see cref="MonoBehaviour.StopCoroutine"/> on a finished coroutine is
	/// a documented no-op.
	/// </para>
	/// <para>
	/// If the host is destroyed while the coroutine is running, Unity logs
	/// an error. The state handles this gracefully by catching
	/// <see cref="MissingReferenceException"/>.
	/// </para>
	/// </remarks>
	public abstract class CoroutineState
		: IFSMState
	{
		protected readonly MonoBehaviour host;

		protected Coroutine currentRoutine;

		protected CoroutineState(MonoBehaviour host)
		{
			this.host = host;
		}

		#region IFSMState

		public virtual IFSMStateMachine ChildMachine => null;

		public virtual ValueTask EnterState(
			IFSMState previousState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			try
			{
				currentRoutine = host.StartCoroutine(
					Routine());
			}
			catch (MissingReferenceException)
			{
				// Host was destroyed — log and continue
				currentRoutine = null;
			}

			return default;
		}

		public virtual ValueTask ExitState(
			IFSMState nextState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			if (currentRoutine != null)
			{
				try
				{
					host.StopCoroutine(currentRoutine);
				}
				catch (MissingReferenceException)
				{
					// Host was destroyed — nothing to stop
				}

				currentRoutine = null;
			}

			return default;
		}

		#endregion

		/// <summary>
		/// The coroutine to run while this state is active.
		/// </summary>
		protected abstract IEnumerator Routine();
	}
}
