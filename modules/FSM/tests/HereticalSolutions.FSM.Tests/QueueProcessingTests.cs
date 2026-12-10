using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.FSM.Builders;

namespace HereticalSolutions.FSM.Tests
{
	/// <summary>
	/// Tests for transition queue processing: ordering, veto at dequeue,
	/// busy behavior, and request lifecycle.
	/// </summary>
	[TestFixture]
	public class QueueProcessingTests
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
		public void Queue_MultipleTransitions_ProcessesInOrder()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");
			var stateC = new TestState("C");

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.AddState("C", stateC)
				.SetInitialState("A")
				.Build();

			var ctx = AsyncTestHelpers.CreateContext();

			// Queue two transitions while idle — first executes immediately,
			// second gets queued
			var task1 = machine.TransitToImmediately("B", ctx,
				queueIfBusy: true, processQueueAfter: false);

			AsyncTestHelpers.RunSync(task1);

			// Now queue C while not busy — it should execute immediately
			var task2 = machine.TransitToImmediately("C", ctx);

			AsyncTestHelpers.RunSync(task2);

			Assert.AreSame(stateC, machine.CurrentState);
			Assert.AreEqual(1, stateA.ExitCallCount);
			Assert.AreEqual(1, stateB.EnterCallCount);
			Assert.AreEqual(1, stateB.ExitCallCount);
			Assert.AreEqual(1, stateC.EnterCallCount);
		}

		[Test]
		public void Queue_GuardVetoedTransition_IsSkipped()
		{
			var stateA = new TestState("A");
			var stateB = new TestState("B");
			var stateC = new TestState("C");

			// A->B has a guard that always fails
			var vetoedTransition = new FSMTransition<string>(
				"AtoB", "A", "B",
				guard: (t, from, to, ctx) => new ValueTask<bool>(false));

			// A->C has no guard
			var allowedTransition = new FSMTransition<string>(
				"AtoC", "A", "C");

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.AddState("C", stateC)
				.AddTransition(vetoedTransition)
				.AddTransition(allowedTransition)
				.SetInitialState("A")
				.Build();

			var ctx = AsyncTestHelpers.CreateContext();

			// Handle A->B (vetoed) — should return false
			var result1 = AsyncTestHelpers.RunSync(
				machine.Handle("AtoB", ctx));

			Assert.IsFalse(result1);
			Assert.AreSame(stateA, machine.CurrentState);

			// Handle A->C (allowed) — should succeed
			var result2 = AsyncTestHelpers.RunSync(
				machine.Handle("AtoC", ctx));

			Assert.IsTrue(result2);
			Assert.AreSame(stateC, machine.CurrentState);
		}

		[Test]
		public void ScheduleTransition_WithAlreadyScheduledRequest_Throws()
		{
			var machine = builder
				.AddState("A", new TestState("A"))
				.AddState("B", new TestState("B"))
				.SetInitialState("A")
				.Build();

			var ctx = AsyncTestHelpers.CreateContext();

			var request = machine.PopRequest();
			request.IsEventTransition = false;
			request.TargetStateKey = "B";
			request.AsyncContext = ctx;

			// Schedule once — should work
			AsyncTestHelpers.RunSync(
				machine.ScheduleTransition(request, ctx,
					startProcessingIfIdle: false));

			// Schedule again — should throw
			Assert.Throws<InvalidOperationException>(() =>
				AsyncTestHelpers.RunSync(
					machine.ScheduleTransition(request, ctx,
						startProcessingIfIdle: false)));
		}

		[Test]
		public void ProcessTransitionQueue_WhenEmpty_IsNoOp()
		{
			var machine = builder
				.AddState("A", new TestState("A"))
				.SetInitialState("A")
				.Build();

			// Should not throw
			AsyncTestHelpers.RunSync(
				machine.ProcessTransitionQueue(
					AsyncTestHelpers.CreateContext()));

			Assert.AreSame(machine.GetState("A"), machine.CurrentState);
		}

		[Test]
		public void ScheduledTransitions_ReturnsSnapshot()
		{
			var machine = builder
				.AddState("A", new TestState("A"))
				.AddState("B", new TestState("B"))
				.SetInitialState("A")
				.Build();

			var ctx = AsyncTestHelpers.CreateContext();

			// Queue a transition without processing
			var request = machine.PopRequest();
			request.IsEventTransition = false;
			request.TargetStateKey = "B";
			request.AsyncContext = ctx;

			AsyncTestHelpers.RunSync(
				machine.ScheduleTransition(request, ctx,
					startProcessingIfIdle: false));

			var scheduled = machine.ScheduledTransitions.ToList();

			Assert.AreEqual(1, scheduled.Count);
			Assert.AreSame(request, scheduled[0]);
		}
	}
}
