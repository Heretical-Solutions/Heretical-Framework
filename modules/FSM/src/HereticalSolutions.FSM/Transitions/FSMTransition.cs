using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.FSM
{
	/// <summary>
	/// Concrete immutable implementation of <see cref="IFSMTransition{TKey}"/>.
	/// </summary>
	/// <typeparam name="TKey">The key type used by the state machine.</typeparam>
	public class FSMTransition<TKey>
		: IFSMTransition<TKey>
	{
		public FSMTransition(
			TKey transitionID,
			TKey fromStateKey,
			TKey toStateKey,
			ETransitionOrder order = ETransitionOrder.EXIT_THEN_ENTER,
			Func<
				IFSMTransition<TKey>,
				IFSMState,
				IFSMState,
				AsyncExecutionContext,
				ValueTask<bool>
			> guard = null)
		{
			TransitionID = transitionID;
			FromStateKey = fromStateKey;
			ToStateKey = toStateKey;
			Order = order;
			Guard = guard;
		}

		#region IFSMTransition

		public TKey TransitionID { get; }

		public TKey FromStateKey { get; }

		public TKey ToStateKey { get; }

		public ETransitionOrder Order { get; }

		public Func<
			IFSMTransition<TKey>,
			IFSMState,
			IFSMState,
			AsyncExecutionContext,
			ValueTask<bool>
		> Guard { get; }

		#endregion

		public override string ToString()
		{
			return $"{TransitionID}: {FromStateKey} -> {ToStateKey}";
		}
	}
}
