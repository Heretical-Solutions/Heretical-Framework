using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.FSM
{
	/// <summary>
	/// Defines a transition between two states, identified by a unique key.
	/// </summary>
	/// <typeparam name="TKey">
	/// The key type. Must match the state machine's key type.
	/// </typeparam>
	public interface IFSMTransition<TKey>
	{
		/// <summary>
		/// Unique identifier for this transition. Used to look up the
		/// transition via <see cref="IFSMStateMachine{TKey,TBaseState}.Handle"/>.
		/// </summary>
		TKey TransitionID { get; }

		/// <summary>
		/// Key of the state the machine must be in for this transition
		/// to be valid.
		/// </summary>
		TKey FromStateKey { get; }

		/// <summary>
		/// Key of the state the machine transitions to.
		/// </summary>
		TKey ToStateKey { get; }

		/// <summary>
		/// The order in which exit and enter are executed.
		/// </summary>
		ETransitionOrder Order { get; }

		/// <summary>
		/// Optional guard predicate. Evaluated at transition time (or at
		/// dequeue time for queued transitions). Return false to veto the
		/// transition. Null means always allow.
		/// </summary>
		/// <remarks>
		/// The guard receives all context as parameters (no closures needed),
		/// making it compatible with serialized/runtime-built machines where
		/// guards are resolved by name from a registry.
		/// </remarks>
		Func<
			IFSMTransition<TKey>,
			IFSMState,
			IFSMState,
			AsyncExecutionContext,
			ValueTask<bool>
		> Guard { get; }
	}
}
