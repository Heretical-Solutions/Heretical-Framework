using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.FSM;

namespace HereticalSolutions.Networking.Extensions
{
	public abstract class NamedStateBase : IFSMState
	{
		public string Name { get; }

		protected NamedStateBase(string name)
		{
			Name = name;
		}

		public IFSMStateMachine ChildMachine => null;

		public abstract ValueTask EnterState(
			IFSMState previousState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx);

		public abstract ValueTask ExitState(
			IFSMState nextState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx);
	}
}