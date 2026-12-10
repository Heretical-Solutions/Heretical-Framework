using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.FSM.Builders;

namespace HereticalSolutions.FSM.Tests
{
	/// <summary>
	/// Tests for shallow hierarchical state machine support via
	/// <see cref="IFSMState.ChildMachine"/>.
	/// </summary>
	[TestFixture]
	public class HierarchicalTests
	{
		private TestSubscribableFactory subscribableFactory;

		[SetUp]
		public void SetUp()
		{
			subscribableFactory = new TestSubscribableFactory();
		}

		[Test]
		public void StateWithChildMachine_EnteringParent_EntersChildInitialState()
		{
			// Build child machine
			var childStateX = new TestState("ChildX");
			var childStateY = new TestState("ChildY");

			var childBuilder = new StateMachineBuilder<string, TestState>()
				.New(subscribableFactory);

			var childMachine = childBuilder
				.AddState("X", childStateX)
				.AddState("Y", childStateY)
				.SetInitialState("X")
				.Build();

			// Build parent machine with a state that owns the child
			var parentStateA = new TestState("ParentA")
			{
				ChildMachine = childMachine
			};
			var parentStateB = new TestState("ParentB");

			var parentBuilder = new StateMachineBuilder<string, TestState>()
				.New(subscribableFactory);

			var parentMachine = parentBuilder
				.AddState("A", parentStateA)
				.AddState("B", parentStateB)
				.SetInitialState("B")
				.Build();

			// Transition to the parent state that has a child machine
			AsyncTestHelpers.RunSync(
				parentMachine.TransitToImmediately(
					"A",
					AsyncTestHelpers.CreateContext()));

			// Child's initial state should have been entered
			Assert.AreEqual(1, childStateX.EnterCallCount);
			Assert.AreEqual(0, childStateY.EnterCallCount);
		}

		[Test]
		public void StateWithChildMachine_ExitingParent_ExitsChildCurrentState()
		{
			// Build child machine
			var childStateX = new TestState("ChildX");

			var childBuilder = new StateMachineBuilder<string, TestState>()
				.New(subscribableFactory);

			var childMachine = childBuilder
				.AddState("X", childStateX)
				.SetInitialState("X")
				.Build();

			// Build parent machine
			var parentStateA = new TestState("ParentA")
			{
				ChildMachine = childMachine
			};
			var parentStateB = new TestState("ParentB");

			var parentBuilder = new StateMachineBuilder<string, TestState>()
				.New(subscribableFactory);

			var parentMachine = parentBuilder
				.AddState("A", parentStateA)
				.AddState("B", parentStateB)
				.SetInitialState("A")
				.Build();

			var ctx = AsyncTestHelpers.CreateContext();

			// Enter parent A (which enters child X)
			AsyncTestHelpers.RunSync(
				parentMachine.TransitToImmediately("B", ctx));

			// Child X should have been exited when parent A was exited
			// (A was initial state, so it wasn't "entered" via transition,
			// but B transition exits A which should exit child X)
			// Note: child X was never entered because A was the initial state
			// and initial states don't get EnterState called.
			// So child X exit count depends on whether the cascade checks
			// CurrentState != null. Child machine's CurrentState is X
			// (set at construction), so it should be exited.
			Assert.AreEqual(1, childStateX.ExitCallCount);
		}

		[Test]
		public void StateWithoutChildMachine_NoCascade()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var builder = new StateMachineBuilder<string, TestState>()
				.New(subscribableFactory);

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.SetInitialState("A")
				.Build();

			// Should not throw — no child machine to cascade
			var result = AsyncTestHelpers.RunSync(
				machine.TransitToImmediately(
					"B",
					AsyncTestHelpers.CreateContext()));

			Assert.IsTrue(result);
			Assert.AreSame(stateB, machine.CurrentState);
		}
	}
}
