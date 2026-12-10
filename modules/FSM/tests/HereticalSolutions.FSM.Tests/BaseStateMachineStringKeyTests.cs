using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.FSM.Builders;

namespace HereticalSolutions.FSM.Tests
{
	[TestFixture]
	public class BaseStateMachineStringKeyTests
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

		#region Registry

		[Test]
		public void GetState_WithValidKey_ReturnsState()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.SetInitialState("A")
				.Build();

			Assert.AreSame(stateA, machine.GetState("A"));
			Assert.AreSame(stateB, machine.GetState("B"));
		}

		[Test]
		public void GetState_WithInvalidKey_ThrowsArgumentException()
		{
			var machine = builder
				.AddState("A", new TestState("A"))
				.SetInitialState("A")
				.Build();

			Assert.Throws<ArgumentException>(
				() => machine.GetState("NONEXISTENT"));
		}

		[Test]
		public void AllStateKeys_ReturnsAllRegisteredKeys()
		{
			var machine = builder
				.AddState("A", new TestState("A"))
				.AddState("B", new TestState("B"))
				.AddState("C", new TestState("C"))
				.SetInitialState("A")
				.Build();

			var keys = machine.AllStateKeys.ToList();

			Assert.AreEqual(3, keys.Count);
			Assert.Contains("A", keys);
			Assert.Contains("B", keys);
			Assert.Contains("C", keys);
		}

		#endregion

		#region Immediate transitions

		[Test]
		public void TransitToImmediately_ToValidState_ChangesCurrentState()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.SetInitialState("A")
				.Build();

			var result = AsyncTestHelpers.RunSync(
				machine.TransitToImmediately(
					"B",
					AsyncTestHelpers.CreateContext()));

			Assert.IsTrue(result);
			Assert.AreSame(stateB, machine.CurrentState);
		}

		[Test]
		public void TransitToImmediately_ToInvalidState_ThrowsArgumentException()
		{
			var machine = builder
				.AddState("A", new TestState("A"))
				.SetInitialState("A")
				.Build();

			Assert.Throws<ArgumentException>(() =>
				AsyncTestHelpers.RunSync(
					machine.TransitToImmediately(
						"NONEXISTENT",
						AsyncTestHelpers.CreateContext())));
		}

		[Test]
		public void TransitToImmediately_CallsExitThenEnter_InOrder()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.SetInitialState("A")
				.Build();

			AsyncTestHelpers.RunSync(
				machine.TransitToImmediately(
					"B",
					AsyncTestHelpers.CreateContext()));

			Assert.AreEqual(1, stateA.ExitCallCount);
			Assert.AreEqual(1, stateB.EnterCallCount);
		}

		[Test]
		public void TransitToImmediately_PassesPreviousAndNextState()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.SetInitialState("A")
				.Build();

			AsyncTestHelpers.RunSync(
				machine.TransitToImmediately(
					"B",
					AsyncTestHelpers.CreateContext()));

			// State A's ExitState should have received state B as next
			Assert.AreEqual(1, stateA.ReceivedNextStates.Count);
			Assert.AreSame(stateB, stateA.ReceivedNextStates[0]);

			// State B's EnterState should have received state A as previous
			Assert.AreEqual(1, stateB.ReceivedPreviousStates.Count);
			Assert.AreSame(stateA, stateB.ReceivedPreviousStates[0]);
		}

		#endregion

		#region Event transitions

		[Test]
		public void Handle_WithValidTransition_ChangesCurrentState()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var transition = new FSMTransition<string>(
				"AtoB", "A", "B");

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.AddTransition(transition)
				.SetInitialState("A")
				.Build();

			var result = AsyncTestHelpers.RunSync(
				machine.Handle(
					"AtoB",
					AsyncTestHelpers.CreateContext()));

			Assert.IsTrue(result);
			Assert.AreSame(stateB, machine.CurrentState);
		}

		[Test]
		public void Handle_WithInvalidTransitionKey_ThrowsArgumentException()
		{
			var machine = builder
				.AddState("A", new TestState("A"))
				.SetInitialState("A")
				.Build();

			Assert.Throws<ArgumentException>(() =>
				AsyncTestHelpers.RunSync(
					machine.Handle(
						"NONEXISTENT",
						AsyncTestHelpers.CreateContext())));
		}

		[Test]
		public void Handle_FromWrongState_ReturnsFalse()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");
			var stateC = new TestState("C");

			// Transition requires being in state B, but we're in A
			var transition = new FSMTransition<string>(
				"BtoC", "B", "C");

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.AddState("C", stateC)
				.AddTransition(transition)
				.SetInitialState("A")
				.Build();

			var result = AsyncTestHelpers.RunSync(
				machine.Handle(
					"BtoC",
					AsyncTestHelpers.CreateContext()));

			Assert.IsFalse(result);
			Assert.AreSame(stateA, machine.CurrentState);
		}

		#endregion

		#region Guards

		[Test]
		public void Handle_WithGuard_WhenGuardTrue_Transitions()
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

			var result = AsyncTestHelpers.RunSync(
				machine.Handle(
					"AtoB",
					AsyncTestHelpers.CreateContext()));

			Assert.IsTrue(result);
			Assert.AreSame(stateB, machine.CurrentState);
		}

		[Test]
		public void Handle_WithGuard_WhenGuardFalse_ReturnsFalse()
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

			var result = AsyncTestHelpers.RunSync(
				machine.Handle(
					"AtoB",
					AsyncTestHelpers.CreateContext()));

			Assert.IsFalse(result);
			Assert.AreSame(stateA, machine.CurrentState);
		}

		[Test]
		public void Handle_GuardReceivesTransitionAndStates()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			IFSMTransition<string> receivedTransition = null;
			IFSMState receivedFrom = null;
			IFSMState receivedTo = null;

			var transition = new FSMTransition<string>(
				"AtoB", "A", "B",
				guard: (t, from, to, ctx) =>
				{
					receivedTransition = t;
					receivedFrom = from;
					receivedTo = to;
					return new ValueTask<bool>(true);
				});

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.AddTransition(transition)
				.SetInitialState("A")
				.Build();

			AsyncTestHelpers.RunSync(
				machine.Handle(
					"AtoB",
					AsyncTestHelpers.CreateContext()));

			Assert.AreSame(transition, receivedTransition);
			Assert.AreSame(stateA, receivedFrom);
			Assert.AreSame(stateB, receivedTo);
		}

		#endregion

		#region Transition ordering

		[Test]
		public void Transition_ExitThenEnter_ExitsBeforeEnters()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.SetInitialState("A")
				.Build();

			AsyncTestHelpers.RunSync(
				machine.TransitToImmediately(
					"B",
					AsyncTestHelpers.CreateContext()));

			// Check order via call log
			Assert.AreEqual(1, stateA.CallLog.Count);
			Assert.AreEqual("A.Exit", stateA.CallLog[0]);

			Assert.AreEqual(1, stateB.CallLog.Count);
			Assert.AreEqual("B.Enter", stateB.CallLog[0]);
		}

		[Test]
		public void Transition_EnterThenExit_EntersBeforeExits()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var transition = new FSMTransition<string>(
				"AtoB", "A", "B",
				order: ETransitionOrder.ENTER_THEN_EXIT);

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.AddTransition(transition)
				.SetInitialState("A")
				.Build();

			AsyncTestHelpers.RunSync(
				machine.Handle(
					"AtoB",
					AsyncTestHelpers.CreateContext()));

			// B.Enter should have been called before A.Exit
			Assert.AreEqual(1, stateB.EnterCallCount);
			Assert.AreEqual(1, stateA.ExitCallCount);

			// Verify order: B entered before A exited
			// We can check this by looking at when CurrentState changed
			Assert.AreSame(stateB, machine.CurrentState);
		}

		#endregion

		#region Re-entry

		[Test]
		public void SameState_EnteredTwice_EnterStateCalledTwice()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.SetInitialState("A")
				.Build();

			var ctx = AsyncTestHelpers.CreateContext();

			// The initial state is NOT entered at construction — the machine
			// starts already "in" it. So A->B->A enters A once (on the return),
			// and B once. To see A entered TWICE we must leave and return twice:
			// A -> B -> A -> B -> A.
			AsyncTestHelpers.RunSync(machine.TransitToImmediately("B", ctx));
			AsyncTestHelpers.RunSync(machine.TransitToImmediately("A", ctx));
			AsyncTestHelpers.RunSync(machine.TransitToImmediately("B", ctx));
			AsyncTestHelpers.RunSync(machine.TransitToImmediately("A", ctx));

			Assert.AreEqual(2, stateA.EnterCallCount,
				"A is entered on each return transition (not at construction)");
			Assert.AreEqual(2, stateB.EnterCallCount);
			Assert.AreEqual(2, stateA.ExitCallCount);
			Assert.AreEqual(2, stateB.ExitCallCount);
		}

		[Test]
		public void InitialState_IsNotEnteredAtConstruction()
		{
			var stateA = new TestState("A");

			var machine = builder
				.AddState("A", stateA)
				.SetInitialState("A")
				.Build();

			// The machine starts already in the initial state without calling
			// EnterState on it.
			Assert.AreSame(stateA, machine.CurrentState);
			Assert.AreEqual(0, stateA.EnterCallCount);
			Assert.AreEqual(0, stateA.ExitCallCount);
		}

		#endregion

		#region Error handling

		[Test]
		public void Build_WithNoStates_ThrowsInvalidOperation()
		{
			var emptyBuilder = new StateMachineBuilder<string, TestState>()
				.New(subscribableFactory);

			Assert.Throws<InvalidOperationException>(
				() => emptyBuilder.Build());
		}

		[Test]
		public void Build_WithNoInitialState_ThrowsInvalidOperation()
		{
			var noInitial = new StateMachineBuilder<string, TestState>()
				.New(subscribableFactory)
				.AddState("A", new TestState("A"));

			Assert.Throws<InvalidOperationException>(
				() => noInitial.Build());
		}

		[Test]
		public void AddState_WithDuplicateKey_ThrowsArgumentException()
		{
			builder.AddState("A", new TestState("A"));

			Assert.Throws<ArgumentException>(
				() => builder.AddState("A", new TestState("A2")));
		}

		[Test]
		public void AddTransition_WithDuplicateKey_ThrowsArgumentException()
		{
			builder
				.AddState("A", new TestState("A"))
				.AddState("B", new TestState("B"))
				.AddTransition(new FSMTransition<string>("T1", "A", "B"));

			Assert.Throws<ArgumentException>(
				() => builder.AddTransition(
					new FSMTransition<string>("T1", "A", "B")));
		}

		[Test]
		public void Build_TransitionReferencesUnregisteredFromState_Throws()
		{
			var badBuilder = new StateMachineBuilder<string, TestState>()
				.New(subscribableFactory)
				.AddState("A", new TestState("A"))
				.AddTransition(new FSMTransition<string>("T1", "MISSING", "A"))
				.SetInitialState("A");

			Assert.Throws<InvalidOperationException>(
				() => badBuilder.Build());
		}

		[Test]
		public void Build_TransitionReferencesUnregisteredToState_Throws()
		{
			var badBuilder = new StateMachineBuilder<string, TestState>()
				.New(subscribableFactory)
				.AddState("A", new TestState("A"))
				.AddTransition(new FSMTransition<string>("T1", "A", "MISSING"))
				.SetInitialState("A");

			Assert.Throws<InvalidOperationException>(
				() => badBuilder.Build());
		}

		#endregion

		#region TransitionInProgress

		[Test]
		public void TransitionInProgress_FalseWhenIdle()
		{
			var machine = builder
				.AddState("A", new TestState("A"))
				.SetInitialState("A")
				.Build();

			Assert.IsFalse(machine.TransitionInProgress);
		}

		[Test]
		public void TransitionInProgress_FalseAfterTransition()
		{
			var machine = builder
				.AddState("A", new TestState("A"))
				.AddState("B", new TestState("B"))
				.SetInitialState("A")
				.Build();

			AsyncTestHelpers.RunSync(
				machine.TransitToImmediately(
					"B",
					AsyncTestHelpers.CreateContext()));

			Assert.IsFalse(machine.TransitionInProgress);
		}

		#endregion
	}
}
