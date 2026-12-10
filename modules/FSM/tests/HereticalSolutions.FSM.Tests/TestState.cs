using System.Collections.Generic;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.FSM.Tests
{
	/// <summary>
	/// Minimal IFSMState implementation for tests. Records enter/exit calls
	/// with ordering information.
	/// </summary>
	public class TestState : IFSMState
	{
		public string Name { get; }

		public IFSMStateMachine ChildMachine { get; set; }

		public List<string> CallLog { get; } = new List<string>();

		public List<IFSMState> ReceivedPreviousStates { get; } =
			new List<IFSMState>();

		public List<IFSMState> ReceivedNextStates { get; } =
			new List<IFSMState>();

		public int EnterCallCount { get; private set; }

		public int ExitCallCount { get; private set; }

		public TestState(string name = null)
		{
			Name = name ?? GetType().Name;
		}

		public virtual ValueTask EnterState(
			IFSMState previousState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			EnterCallCount++;

			CallLog.Add($"{Name}.Enter");

			ReceivedPreviousStates.Add(previousState);

			return default;
		}

		public virtual ValueTask ExitState(
			IFSMState nextState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			ExitCallCount++;

			CallLog.Add($"{Name}.Exit");

			ReceivedNextStates.Add(nextState);

			return default;
		}

		public override string ToString() => Name;
	}
}
