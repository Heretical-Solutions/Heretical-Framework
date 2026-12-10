using System;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.FSM.Builders;

namespace HereticalSolutions.FSM.Tests
{
	/// <summary>
	/// Regression tests for the two core atomicity fixes:
	/// 1. currentStateKey is assigned inside PerformTransition at the same
	///    point as currentState — they can never diverge on exceptions.
	/// 2. ProcessTransitionQueue holds queueProcessing for the entire drain,
	///    closing the re-entrancy window during async guard evaluation.
	/// </summary>
	[TestFixture]
	public class AtomicityRegressionTests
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
		public void EnterThrows_CurrentStateAndKey_StayConsistent()
		{
			var stateA = new TestState("A");
			var stateB = new ThrowOnEnterState("B");

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.SetInitialState("A")
				.Build();

			Assert.Throws<InvalidOperationException>(() =>
				AsyncTestHelpers.RunSync(
					machine.TransitToImmediately(
						"B",
						AsyncTestHelpers.CreateContext())));

			// EXIT_THEN_ENTER: exit of A succeeded, state flipped to B,
			// then B.EnterState threw. Per spec, the machine IS in the new
			// state (exit already happened; we can't un-exit).
			Assert.AreSame(stateB, machine.CurrentState);

			// Prove key consistency: a transition registered From "B" must
			// now be accepted (the machine knows it's in B). If
			// currentStateKey were stale ("A"), this would be vetoed.
			var stateC = new TestState("C");

			var machine2 = new StateMachineBuilder<string, TestState>()
				.New(subscribableFactory)
				.AddState("A", new TestState("A"))
				.AddState("B", stateB)
				.AddState("C", stateC)
				.AddTransition(new FSMTransition<string>("BtoC", "B", "C"))
				.SetInitialState("A")
				.Build();

			Assert.Throws<InvalidOperationException>(() =>
				AsyncTestHelpers.RunSync(
					machine2.TransitToImmediately(
						"B",
						AsyncTestHelpers.CreateContext())));

			// Now in B (with the throw behind us). Handle B->C must validate
			// against currentStateKey == "B" and succeed.
			var result = AsyncTestHelpers.RunSync(
				machine2.Handle("BtoC", AsyncTestHelpers.CreateContext()));

			Assert.IsTrue(result);
			Assert.AreSame(stateC, machine2.CurrentState);
		}

		[Test]
		public void QueueDrain_AsyncGuard_DoesNotOpenReentrancyWindow()
		{
			// State A -> B via a transition whose guard awaits (yields).
			// While the drain is suspended inside that guard, a probing
			// transition issued from ANOTHER thread must observe the machine
			// as busy (queueProcessing == true) and refuse/queue rather than
			// execute inline.
			//
			// The probe runs INSIDE the guard (which executes on the drain's
			// thread-pool thread), so the main thread is never blocked on a
			// main-thread-posted continuation — no editor deadlock.
			var stateA = new TestState("A");
			var stateB = new TestState("B");
			var stateC = new TestState("C");

			bool probeResult = true; // assume not-busy; test proves otherwise
			bool probeRan = false;

			// Declared before the lambda so the closure can capture it;
			// assigned after Build().
			BaseStateMachine<string, TestState> machine = null;

			var guardedTransition = new FSMTransition<string>(
				"AtoB", "A", "B",
				guard: async (t, from, to, ctx) =>
				{
					await Task.Yield(); // real suspension mid-drain

					// We are now mid-drain, suspended on the guard. Probe the
					// machine's busy state from THIS (drain) thread. With
					// queueProcessing held, the machine must report busy and
					// refuse the non-queueing immediate transition.
					probeResult = await machine.TransitToImmediately(
						"C", ctx,
						queueIfBusy: false,
						processQueueAfter: false);

					probeRan = true;

					return true;
				});

			machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.AddState("C", stateC)
				.AddTransition(guardedTransition)
				.AddTransition(new FSMTransition<string>("BtoC", "B", "C"))
				.SetInitialState("A")
				.Build();

			var ctx = AsyncTestHelpers.CreateContext();

			// Queue the guarded transition without starting processing.
			var request = machine.PopRequest();
			request.IsEventTransition = true;
			request.TransitionKey = "AtoB";
			request.AsyncContext = ctx;

			AsyncTestHelpers.RunSync(
				machine.ScheduleTransition(request, ctx,
					startProcessingIfIdle: false));

			// Drain on a thread-pool thread. The guard's Task.Yield posts its
			// continuation to the thread pool (no SynchronizationContext), so
			// the probe inside the guard runs on the pool too — the main
			// thread just waits on the ManualResetEventSlim, never on a
			// main-thread continuation. No deadlock.
			AsyncTestHelpers.RunSyncDetached(async () =>
			{
				await machine.ProcessTransitionQueue(ctx).AsTask();
			});

			Assert.IsTrue(probeRan, "Guard should have executed the probe");
			Assert.IsFalse(probeResult,
				"Machine should report busy while the queue drain is suspended on an async guard");

			Assert.AreSame(stateB, machine.CurrentState);
		}

		private class ThrowOnEnterState : TestState
		{
			public ThrowOnEnterState(string name) : base(name) { }

			public override ValueTask EnterState(
				IFSMState previousState,
				IFSMTransitionRequest request,
				AsyncExecutionContext ctx)
			{
				throw new InvalidOperationException("Enter failed");
			}
		}
	}
}
