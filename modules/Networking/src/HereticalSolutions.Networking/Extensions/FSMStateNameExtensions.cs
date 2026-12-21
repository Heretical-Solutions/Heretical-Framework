using HereticalSolutions.FSM;

namespace HereticalSolutions.Networking.Extensions
{
	public static class FSMStateNameExtensions
	{
		public static string GetCurrentStateName<TKey, TBaseState>(this IFSMStateMachine<TKey, TBaseState> machine)
			where TBaseState : IFSMState
		{
			var state = machine.CurrentState;

			if (state is NamedStateBase named)
				return named.Name;

			return state.GetType().Name;
		}
	}
}