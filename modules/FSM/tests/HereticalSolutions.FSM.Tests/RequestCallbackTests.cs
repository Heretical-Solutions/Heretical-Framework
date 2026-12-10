using System;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.FSM.Builders;
using HereticalSolutions.Delegates;

namespace HereticalSolutions.FSM.Tests
{
	/// <summary>
	/// Tests for per-request lifecycle callbacks
	/// (OnPreviousStateExited, OnNextStateEntered).
	/// </summary>
	[TestFixture]
	public class RequestCallbackTests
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
		public void OnPreviousStateExited_CalledAfterExit()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.SetInitialState("A")
				.Build();

			var ctx = AsyncTestHelpers.CreateContext();

			TestState exitedState = null;

			var request = machine.PopRequest();
			request.IsEventTransition = false;
			request.TargetStateKey = "B";
			request.AsyncContext = ctx;

			// Subscribe to the exit callback via the Delegates Subscribe<T> extension
			request.OnPreviousStateExited.Subscribe<TestState>(
				state => exitedState = state);

			AsyncTestHelpers.RunSync(
				machine.ScheduleTransition(request, ctx));

			Assert.AreSame(stateA, exitedState);
		}

		[Test]
		public void OnNextStateEntered_CalledAfterEnter()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.SetInitialState("A")
				.Build();

			var ctx = AsyncTestHelpers.CreateContext();

			TestState enteredState = null;

			var request = machine.PopRequest();
			request.IsEventTransition = false;
			request.TargetStateKey = "B";
			request.AsyncContext = ctx;

			// Subscribe to the enter callback via the Delegates Subscribe<T> extension
			request.OnNextStateEntered.Subscribe<TestState>(
				state => enteredState = state);

			AsyncTestHelpers.RunSync(
				machine.ScheduleTransition(request, ctx));

			Assert.AreSame(stateB, enteredState);
		}
	}
}
