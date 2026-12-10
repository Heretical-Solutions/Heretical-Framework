using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.FSM.Builders;

namespace HereticalSolutions.FSM.Tests
{
	/// <summary>
	/// Tests for PARALLEL transition ordering and async state behavior.
	/// </summary>
	/// <remarks>
	/// These tests exercise genuinely-async paths (Task.Yield / Task.Delay).
	/// They MUST run via <see cref="AsyncTestHelpers.RunSyncDetached"/> so the
	/// async chain executes on a thread-pool thread with no SynchronizationContext.
	/// Running them via RunSync on Unity's main thread deadlocks the editor:
	/// the blocked main thread can never pump the continuations the test is
	/// waiting on.
	/// </remarks>
	[TestFixture]
	public class ParallelOrderingTests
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
		public void Transition_Parallel_BothCompleteBeforeCurrentStateUpdates()
		{
			var stateA = new AsyncTestState("A");
			var stateB = new AsyncTestState("B");

			var transition = new FSMTransition<string>(
				"AtoB", "A", "B",
				order: ETransitionOrder.PARALLEL);

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.AddTransition(transition)
				.SetInitialState("A")
				.Build();

			// Detached: the async continuations run on the thread pool.
			AsyncTestHelpers.RunSyncDetached(async () =>
			{
				await machine.Handle(
					"AtoB",
					AsyncTestHelpers.CreateContext()).AsTask();
			});

			// Both should have completed
			Assert.AreEqual(1, stateA.ExitCallCount);
			Assert.AreEqual(1, stateB.EnterCallCount);
			Assert.AreSame(stateB, machine.CurrentState);
		}

		[Test]
		public void Transition_Parallel_ExitAndEnterOverlap()
		{
			// Deterministic overlap proof via a two-phase rendezvous.
			// Each state signals when it STARTS its phase, then WAITS for the
			// peer to start its phase before completing. If the machine ran
			// exit and enter sequentially, this rendezvous would deadlock
			// (the first would wait forever for the second to start). The fact
			// that the transition completes at all PROVES the two overlapped.
			//
			// Runs detached on the thread pool (no SynchronizationContext), so
			// the blocking waits don't deadlock the editor's main thread.
			var stateA = new RendezvousState("A");
			var stateB = new RendezvousState("B");

			// Wire the rendezvous: A's exit waits for B's enter to start,
			// B's enter waits for A's exit to start.
			stateA.ExitStartedGate = new ManualResetEventSlim(false);
			stateB.EnterStartedGate = new ManualResetEventSlim(false);

			stateA.ExitWaitFor = stateB.EnterStartedGate;
			stateB.EnterWaitFor = stateA.ExitStartedGate;

			var transition = new FSMTransition<string>(
				"AtoB", "A", "B",
				order: ETransitionOrder.PARALLEL);

			var machine = builder
				.AddState("A", stateA)
				.AddState("B", stateB)
				.AddTransition(transition)
				.SetInitialState("A")
				.Build();

			// If PARALLEL is broken (runs sequentially), this deadlocks and the
			// test framework times it out — which is itself the failure signal.
			AsyncTestHelpers.RunSyncDetached(async () =>
			{
				await machine.Handle(
					"AtoB",
					AsyncTestHelpers.CreateContext()).AsTask();
			});

			Assert.AreEqual(1, stateA.ExitCallCount);
			Assert.AreEqual(1, stateB.EnterCallCount);
			Assert.AreSame(stateB, machine.CurrentState);
		}

		/// <summary>
		/// Test state that signals when its phase starts, then blocks until a
		/// peer gate is set — proving the peer's phase ran concurrently.
		/// </summary>
		private class RendezvousState : TestState
		{
			/// <summary>Set when this state's Exit begins.</summary>
			public ManualResetEventSlim ExitStartedGate;

			/// <summary>Set when this state's Enter begins.</summary>
			public ManualResetEventSlim EnterStartedGate;

			/// <summary>Gate this state's Exit waits on before completing.</summary>
			public ManualResetEventSlim ExitWaitFor;

			/// <summary>Gate this state's Enter waits on before completing.</summary>
			public ManualResetEventSlim EnterWaitFor;

			public RendezvousState(string name) : base(name) { }

			public override async ValueTask EnterState(
				IFSMState previousState,
				IFSMTransitionRequest request,
				AsyncExecutionContext ctx)
			{
				EnterStartedGate?.Set();

				if (EnterWaitFor != null)
				{
					// Blocking wait on a thread-pool thread is fine — it just
					// idles that worker until the peer signals. This is what
					// proves concurrency: we only proceed once the peer started.
					await Task.Run(() => EnterWaitFor.Wait());
				}

				await base.EnterState(previousState, request, ctx);
			}

			public override async ValueTask ExitState(
				IFSMState nextState,
				IFSMTransitionRequest request,
				AsyncExecutionContext ctx)
			{
				ExitStartedGate?.Set();

				if (ExitWaitFor != null)
				{
					await Task.Run(() => ExitWaitFor.Wait());
				}

				await base.ExitState(nextState, request, ctx);
			}
		}

		/// <summary>
		/// Minimal async state for the completion test — yields so the
		/// transition genuinely suspends.
		/// </summary>
		private class AsyncTestState : TestState
		{
			public AsyncTestState(string name) : base(name) { }

			public override async ValueTask EnterState(
				IFSMState previousState,
				IFSMTransitionRequest request,
				AsyncExecutionContext ctx)
			{
				await Task.Yield();

				await base.EnterState(previousState, request, ctx);
			}

			public override async ValueTask ExitState(
				IFSMState nextState,
				IFSMTransitionRequest request,
				AsyncExecutionContext ctx)
			{
				await Task.Yield();

				await base.ExitState(nextState, request, ctx);
			}
		}
	}
}
