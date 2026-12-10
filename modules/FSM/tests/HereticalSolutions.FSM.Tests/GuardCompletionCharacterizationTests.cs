using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.FSM.Builders;

namespace HereticalSolutions.FSM.Tests
{
	/// <summary>
	/// Characterization tests for the completion of a guarded transition.
	/// A transition whose guard evaluates to true completes with a normally
	/// completed task (not canceled, not faulted) and leaves the machine in the
	/// target state; a guard that vetoes the transition also completes normally
	/// with a false result and leaves the machine in its current state. In both
	/// cases the completion path resets <see cref="IFSMStateMachine.TransitionInProgress"/>
	/// and never cancels the transition task.
	/// </summary>
	/// <remarks>
	/// The state machine evaluates the guard as a plain awaited boolean and
	/// completes the transition through its ordering methods; neither the guard
	/// evaluation nor the completion path observes or acts on the execution
	/// context's cancellation token, so a successful transition is never reported
	/// as canceled.
	/// </remarks>
	[TestFixture]
	public class GuardCompletionCharacterizationTests
	{
		private TestSubscribableFactory subscribableFactory;

		private StateMachineBuilder<string, TestState> builder;

		[SetUp]
		public void SetUp()
		{
			subscribableFactory = new TestSubscribableFactory();

			builder = new StateMachineBuilder<string, TestState>()
				.New(subscribableFactory);
		}

		[Test]
		public void Handle_GuardTrue_TransitionCompletesWithNonCanceledTask()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var transition = new FSMTransition<string>(
				"AtoB", "A", "B",
				guard: (t, from, to, ctx) => new ValueTask<bool>(true));

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.AddTransition(transition)
				.SetInitialState("A")
				.Build();

			var task = machine
				.Handle("AtoB", AsyncTestHelpers.CreateContext())
				.AsTask();

			bool result = task.GetAwaiter().GetResult();

			Assert.IsTrue(result);
			Assert.IsFalse(task.IsCanceled);
			Assert.IsFalse(task.IsFaulted);
			Assert.AreSame(stateB, machine.CurrentState);
			Assert.IsFalse(machine.TransitionInProgress);
		}

		[Test]
		public void Handle_GuardFalse_TransitionCompletesWithNonCanceledFalse()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var transition = new FSMTransition<string>(
				"AtoB", "A", "B",
				guard: (t, from, to, ctx) => new ValueTask<bool>(false));

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.AddTransition(transition)
				.SetInitialState("A")
				.Build();

			var task = machine
				.Handle("AtoB", AsyncTestHelpers.CreateContext())
				.AsTask();

			bool result = task.GetAwaiter().GetResult();

			Assert.IsFalse(result);
			Assert.IsFalse(task.IsCanceled);
			Assert.IsFalse(task.IsFaulted);
			Assert.AreSame(stateA, machine.CurrentState);
			Assert.IsFalse(machine.TransitionInProgress);
		}
	}
}