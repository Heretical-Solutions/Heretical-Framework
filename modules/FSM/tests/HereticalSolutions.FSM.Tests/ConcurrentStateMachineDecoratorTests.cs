using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Delegates;
using HereticalSolutions.FSM.Builders;
using HereticalSolutions.FSM.Concurrent;

using NUnit.Framework;

namespace HereticalSolutions.FSM.Tests
{
	using Guard = Func<
		IFSMTransition<string>,
		IFSMState,
		IFSMState,
		AsyncExecutionContext,
		ValueTask<bool>>;

	/// <summary>
	/// Regressions for the logical-operation coordination contract of
	/// <see cref="ConcurrentStateMachineDecorator{TKey, TBaseState}"/>:
	/// one transition together with its queue drain runs as a single
	/// serialized operation. Interleavings are driven deterministically by
	/// pumping continuations through a test-controlled
	/// <see cref="SynchronizationContext"/> and gating state/guard phases
	/// with <see cref="TaskCompletionSource{TResult}"/> — no timing waits.
	/// The serialized reference outcome for each request chain is a plain
	/// sequential run of the same chain on an undecorated machine (the
	/// oracle).
	/// </summary>
	[TestFixture]
	public class ConcurrentStateMachineDecoratorTests
	{
		#region Harness

		/// <summary>
		/// Queues posted continuations for one-at-a-time pumping.
		/// </summary>
		private sealed class PumpContext : SynchronizationContext
		{
			private readonly Queue<KeyValuePair<SendOrPostCallback, object>> queue =
				new Queue<KeyValuePair<SendOrPostCallback, object>>();

			public override void Post(SendOrPostCallback d, object state)
			{
				lock (queue)
				{
					queue.Enqueue(
						new KeyValuePair<SendOrPostCallback, object>(d, state));
				}
			}

			public override void Send(SendOrPostCallback d, object state)
			{
				Post(d, state);
			}

			public int PendingCount
			{
				get
				{
					lock (queue)
					{
						return queue.Count;
					}
				}
			}

			/// <summary>
			/// Runs queued continuations until none remain. Bounded to
			/// surface divergence instead of hanging the suite.
			/// </summary>
			public void PumpAll()
			{
				var steps = 0;

				while (true)
				{
					KeyValuePair<SendOrPostCallback, object> item;

					lock (queue)
					{
						if (queue.Count == 0)
						{
							return;
						}

						item = queue.Dequeue();
					}

					item.Key(item.Value);

					steps++;

					if (steps > 10_000)
					{
						throw new InvalidOperationException("PUMP DIVERGED");
					}
				}
			}
		}

		/// <summary>
		/// Records phase labels and witnesses overlap: the depth of
		/// concurrently-entered phases and its maximum.
		/// </summary>
		private sealed class Recorder
		{
			private readonly object gate = new object();

			private int depth;

			public List<string> StateLog { get; } = new List<string>();

			public int MaxDepth { get; private set; }

			public void Begin(string label)
			{
				lock (gate)
				{
					depth++;

					if (depth > MaxDepth)
					{
						MaxDepth = depth;
					}

					StateLog.Add(label);
				}
			}

			public void End()
			{
				lock (gate)
				{
					depth--;

					if (depth < 0)
					{
						throw new InvalidOperationException(
							"RECORDER DEPTH UNDERFLOW");
					}
				}
			}
		}

		/// <summary>
		/// TestState whose enter/exit phases can be held open on a
		/// completion source, can throw, and can run extra callback body
		/// (e.g. a reentrant schedule call) before the hold.
		/// </summary>
		private sealed class GatedState : TestState
		{
			private readonly Recorder recorder;

			public TaskCompletionSource<bool> HoldEnter;

			public bool ThrowOnEnter;

			public Func<AsyncExecutionContext, ValueTask> OnEnterBody;

			public GatedState(string name, Recorder recorder)
				: base(name)
			{
				this.recorder = recorder;
			}

			public override async ValueTask EnterState(
				IFSMState previousState,
				IFSMTransitionRequest request,
				AsyncExecutionContext ctx)
			{
				await base.EnterState(previousState, request, ctx);

				recorder.Begin($"{Name}.Enter");

				try
				{
					if (OnEnterBody != null)
					{
						await OnEnterBody(ctx);
					}

					if (HoldEnter != null)
					{
						await HoldEnter.Task;
					}

					if (ThrowOnEnter)
					{
						throw new InvalidOperationException(
							"ENTER FAILED: " + Name);
					}
				}
				finally
				{
					recorder.End();
				}
			}

			public override ValueTask ExitState(
				IFSMState nextState,
				IFSMTransitionRequest request,
				AsyncExecutionContext ctx)
			{
				base.ExitState(nextState, request, ctx);

				recorder.Begin($"{Name}.Exit");

				recorder.End();

				return default;
			}
		}

		private sealed class MachineFixture
		{
			public Recorder Recorder { get; }

			public BaseStateMachine<string, GatedState> Machine { get; }

			public ConcurrentStateMachineDecorator<string, GatedState> Decorator { get; }

			public Dictionary<string, GatedState> States { get; }

			public AsyncExecutionContext Ctx { get; }

			private MachineFixture(
				Recorder recorder,
				BaseStateMachine<string, GatedState> machine,
				ConcurrentStateMachineDecorator<string, GatedState> decorator,
				Dictionary<string, GatedState> states)
			{
				Recorder = recorder;

				Machine = machine;

				Decorator = decorator;

				States = states;

				Ctx = AsyncTestHelpers.CreateContext();
			}

			/// <summary>
			/// Builds the A -&gt; B -&gt; C -&gt; D chain (t1, t2, t3) plus
			/// the alternate tX: A -&gt; C over gated states, wrapped in the
			/// decorator.
			/// </summary>
			public static MachineFixture BuildDecorated(
				Guard guard1 = null,
				Guard guard2 = null,
				Guard guard3 = null,
				Guard guardX = null)
			{
				var recorder = new Recorder();

				var states = CreateStates(recorder);

				var machine = BuildMachine(states, guard1, guard2, guard3, guardX);

				return new MachineFixture(
					recorder,
					machine,
					new ConcurrentStateMachineDecorator<string, GatedState>(machine),
					states);
			}

			public static Dictionary<string, GatedState> CreateStates(
				Recorder recorder)
			{
				return new Dictionary<string, GatedState>
				{
					["A"] = new GatedState("A", recorder),
					["B"] = new GatedState("B", recorder),
					["C"] = new GatedState("C", recorder),
					["D"] = new GatedState("D", recorder),
					["E"] = new GatedState("E", recorder),
				};
			}

			public static BaseStateMachine<string, GatedState> BuildMachine(
				Dictionary<string, GatedState> states,
				Guard guard1 = null,
				Guard guard2 = null,
				Guard guard3 = null,
				Guard guardX = null,
				Guard guard4 = null)
			{
				return new StateMachineBuilder<string, GatedState>()
					.New(new TestSubscribableFactory())
					.AddState("A", states["A"])
					.AddState("B", states["B"])
					.AddState("C", states["C"])
					.AddState("D", states["D"])
					.AddState("E", states["E"])
					.AddTransition(new FSMTransition<string>("t1", "A", "B", ETransitionOrder.EXIT_THEN_ENTER, guard1))
					.AddTransition(new FSMTransition<string>("t2", "B", "C", ETransitionOrder.EXIT_THEN_ENTER, guard2))
					.AddTransition(new FSMTransition<string>("t3", "C", "D", ETransitionOrder.EXIT_THEN_ENTER, guard3))
					.AddTransition(new FSMTransition<string>("t4", "D", "E", ETransitionOrder.EXIT_THEN_ENTER, guard4))
					.AddTransition(new FSMTransition<string>("tX", "A", "C", ETransitionOrder.EXIT_THEN_ENTER, guardX))
					.SetInitialState("A")
					.Build();
			}

			/// <summary>
			/// Guard factory: the guard suspends on
			/// <paramref name="hold"/> before allowing the transition, so
			/// the machine stays "no transition in progress" while callers
			/// arrive.
			/// </summary>
			public static Guard GatedGuard(
				TaskCompletionSource<bool> hold)
			{
				return async (transition, fromState, toState, ctx) =>
				{
					await hold.Task;

					return true;
				};
			}

			public static TaskCompletionSource<bool> NewHold()
			{
				return new TaskCompletionSource<bool>(
					TaskCreationOptions.RunContinuationsAsynchronously);
			}

			/// <summary>
			/// Hold whose completion resumes the awaiter through the captured
			/// synchronization context without a thread-pool hop, so a pump
			/// drains the whole continuation chain deterministically. Used for
			/// async transition guards.
			/// </summary>
			public static TaskCompletionSource<bool> NewInlineHold()
			{
				return new TaskCompletionSource<bool>();
			}

			/// <summary>
			/// Sequential reference: runs the given request chain one call
			/// at a time on an undecorated machine with synchronous states
			/// and returns the final state name and the state-phase log.
			/// </summary>
			public static (string Final, List<string> Log) RunOracle(
				Func<BaseStateMachine<string, GatedState>, AsyncExecutionContext, ValueTask<bool>>[] sequence)
			{
				var recorder = new Recorder();

				var states = CreateStates(recorder);

				var machine = BuildMachine(states);

				var ctx = AsyncTestHelpers.CreateContext();

				AsyncTestHelpers.RunSyncDetached(async () =>
				{
					foreach (var step in sequence)
					{
						await step(machine, ctx);
					}
				});

			return (machine.CurrentState.Name, recorder.StateLog);
		}
	}

	/// <summary>
	/// Minimal <see cref="IFSMStateMachine{TKey, TBaseState}"/> whose drain
	/// and busy state the void-overload regressions drive directly. Its
	/// <see cref="ScheduleTransition"/> can be made to throw or to suspend,
	/// and it can report a transition in progress while nothing is
	/// executing, so a stale recognition flag shows up as a call that is
	/// delegated to the busy wrapped machine instead of waiting for the
	/// gate.
	/// </summary>
	private sealed class ScriptedMachine : IFSMStateMachine<string, GatedState>
	{
		private readonly GatedState current =
			new GatedState("A", new Recorder());

		public readonly List<string> Calls = new List<string>();

		public readonly List<IFSMTransitionRequest> Drains =
			new List<IFSMTransitionRequest>();

		public bool TransitionInProgressValue;

		public IFSMTransitionRequest ThrowOnSchedule;

		public TaskCompletionSource<bool> HoldSchedule;

		public bool TransitionInProgress => TransitionInProgressValue;

		IFSMState IFSMStateMachine.CurrentState => current;

		public ISubscribable OnCurrentStateChangeStarted => null;

		public ISubscribable OnCurrentStateChangeFinished => null;

		public ISubscribable OnTransitionFired => null;

		public GatedState CurrentState => current;

		public GatedState GetState(string key) => current;

		public IEnumerable<string> AllStateKeys => new[] { "A" };

		public IEnumerable<IFSMTransitionRequest> ScheduledTransitions =>
			new List<IFSMTransitionRequest>(Drains);

		public ValueTask<bool> Handle(
			string transitionKey,
			AsyncExecutionContext ctx,
			bool queueIfBusy = true,
			bool processQueueAfter = true)
		{
			Calls.Add("Handle:" + transitionKey);

			return new ValueTask<bool>(true);
		}

		public ValueTask<bool> TransitToImmediately(
			string targetStateKey,
			AsyncExecutionContext ctx,
			bool queueIfBusy = true,
			bool processQueueAfter = true)
		{
			Calls.Add("TransitToImmediately:" + targetStateKey);

			return new ValueTask<bool>(true);
		}

		public async ValueTask ScheduleTransition(
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx,
			bool startProcessingIfIdle = true)
		{
			Calls.Add("ScheduleTransition");

			if (HoldSchedule != null)
			{
				await HoldSchedule.Task;
			}

			if (ReferenceEquals(request, ThrowOnSchedule))
			{
				throw new InvalidOperationException("DRAIN FAILED");
			}

			Drains.Add(request);
		}

		public ValueTask ProcessTransitionQueue(AsyncExecutionContext ctx)
		{
			Calls.Add("ProcessTransitionQueue");

			return default;
		}
	}

	/// <summary>
	/// Liveness bound for a descendant gate, in milliseconds. It never
		/// orders the scenario: the descendant's enqueue is sequenced ahead
		/// of the hold release that lets the operation proceed, so the
		/// serialized outcome is timing-independent. The bound only converts
		/// a call that wrongly waits for the operation gate into a reported
		/// failure instead of an indefinite stall.
		/// </summary>
		private const int DescendantBoundMs = 10_000;

		/// <summary>
		/// Runs a test body under a pumped synchronization context so every
		/// awaiting continuation is queued for deterministic single-thread
		/// pumping. Restores the previous context afterwards.
		/// </summary>
		private static void RunPumped(Action<PumpContext> body)
		{
			var previous = SynchronizationContext.Current;

			var pump = new PumpContext();

			SynchronizationContext.SetSynchronizationContext(pump);

			try
			{
				body(pump);
			}
			finally
			{
				SynchronizationContext.SetSynchronizationContext(previous);
			}
		}

		#endregion

		#region (a) two concurrent Handles serialize

		[Test]
		public void TwoConcurrentHandles_BothObservingIdle_SerializeWithoutOverlap()
		{
			var hold1 = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated(
				MachineFixture.GatedGuard(hold1));

			var oracle = MachineFixture.RunOracle(
				new Func<BaseStateMachine<string, GatedState>, AsyncExecutionContext, ValueTask<bool>>[]
				{
					(m, ctx) => m.Handle("t1", ctx),
					(m, ctx) => m.Handle("t2", ctx),
				});

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				// Suspended inside t1's guard: the machine has not entered
				// a transition yet, so a second caller arriving now would
				// observe idle.
				Assert.That(h1.IsCompleted, Is.False);

				var h2 = fixture.Decorator.Handle("t2", fixture.Ctx);

				hold1.SetResult(true);

				pump.PumpAll();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(h2.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo(oracle.Final));
				Assert.That(fixture.Recorder.StateLog, Is.EqualTo(oracle.Log));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
			});
		}

		#endregion

		#region (b) direct TransitToImmediately overlapping an active transition

		[Test]
		public void DirectTransitOverlappingActiveTransition_Serialized()
		{
			var hold1 = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated(
				MachineFixture.GatedGuard(hold1));

			var oracle = MachineFixture.RunOracle(
				new Func<BaseStateMachine<string, GatedState>, AsyncExecutionContext, ValueTask<bool>>[]
				{
					(m, ctx) => m.Handle("t1", ctx),
					(m, ctx) => m.TransitToImmediately("C", ctx),
				});

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				Assert.That(h1.IsCompleted, Is.False);

				// Direct transit while t1 is mid-guard: the wrapped machine
				// still reports no transition in progress.
				var h2 = fixture.Decorator.TransitToImmediately("C", fixture.Ctx);

				hold1.SetResult(true);

				pump.PumpAll();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(h2.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo(oracle.Final));
				Assert.That(fixture.Recorder.StateLog, Is.EqualTo(oracle.Log));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
			});
		}

		#endregion

		#region (c) same-tick requests do not read stale state

		[Test]
		public void SameTickRequests_FromSameFlow_DoNotStaleAcceptOrOverlap()
		{
			var hold1 = MachineFixture.NewHold();
			var holdB = MachineFixture.NewHold();
			var holdC = MachineFixture.NewHold();

			// t1: A -> B (gated guard) and tX: A -> C both originate from A.
			// Issued on the same tick, a stale reader sees state A for both
			// and accepts tX alongside the in-flight t1, overlapping their
			// enter phases.
			var fixture = MachineFixture.BuildDecorated(
				MachineFixture.GatedGuard(hold1));

			fixture.States["B"].HoldEnter = holdB;
			fixture.States["C"].HoldEnter = holdC;

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				Assert.That(h1.IsCompleted, Is.False);

				var hx = fixture.Decorator.Handle("tX", fixture.Ctx);

				hold1.SetResult(true);

				pump.PumpAll();

				// t1 is now suspended inside B.Enter; the serialized tX has
				// not started.
				holdB.SetResult(true);

				pump.PumpAll();

				holdC.SetResult(true);

				pump.PumpAll();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);

				// tX is evaluated against the FRESH state (B): correctly
				// vetoed instead of stale-accepted.
				Assert.That(hx.GetAwaiter().GetResult(), Is.False);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("B"));
				Assert.That(
					fixture.Recorder.StateLog,
					Is.EqualTo(new List<string> { "A.Exit", "B.Enter" }));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
			});
		}

		#endregion

		#region (d) ScheduleTransition from EnterState does not deadlock

		[Test]
		public void ScheduleTransitionFromEnterState_NoDeadlock_DrainsAfter()
		{
			var fixture = MachineFixture.BuildDecorated();

			fixture.States["B"].OnEnterBody = ctx =>
			{
				var request = fixture.Machine.PopRequest();

				request.IsEventTransition = true;
				request.TransitionKey = "t2";

				return fixture.Decorator.ScheduleTransition(request, ctx);
			};

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				pump.PumpAll();

				// The reentrant schedule call must not wait for the gate
				// held by the operation its callback runs inside.
				Assert.That(h1.IsCompleted, Is.True);
				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("C"));
				Assert.That(
					fixture.Recorder.StateLog,
					Is.EqualTo(new List<string> { "A.Exit", "B.Enter", "B.Exit", "C.Enter" }));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
			});
		}

		#endregion

		#region (e) queueIfBusy:false while busy returns false

		[Test]
		public void QueueIfBusyFalse_WhileOperationBusy_ReturnsFalse()
		{
			var hold1 = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated(
				MachineFixture.GatedGuard(hold1));

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				Assert.That(h1.IsCompleted, Is.False);

				// Rejection request while the operation is in flight.
				var h2 = fixture.Decorator.TransitToImmediately(
					"C",
					fixture.Ctx,
					queueIfBusy: false);

				hold1.SetResult(true);

				pump.PumpAll();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(h2.GetAwaiter().GetResult(), Is.False);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("B"));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
			});
		}

		#endregion

		#region (f) cancellation while waiting

		[Test]
		public void CancellationWhileWaiting_PropagatesWithoutCorruptingState()
		{
			var hold1 = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated(
				MachineFixture.GatedGuard(hold1));

			using (var cts = new CancellationTokenSource())
			{
				var canceledCtx = new AsyncExecutionContext
				{
					CancellationToken = cts.Token,
					Progress = null,
					ProgressLogger = null,
				};

				RunPumped(pump =>
				{
					var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

					Assert.That(h1.IsCompleted, Is.False);

					// The canceled waiter runs on a pool flow so its
					// cancellation delivery does not depend on the pumped
					// context. The gate stays held by h1 until the guard
					// is released, so the waiter's outcome is
					// deterministic: it is canceled before it can ever
					// reach the machine.
					var h2 = Task.Run(
						() => fixture.Decorator.Handle("t2", canceledCtx).AsTask());

					cts.Cancel();

					// TaskCanceledException derives from
					// OperationCanceledException; the documented surface
					// is the base type.
					Assert.Catch<OperationCanceledException>(
						() => h2.GetAwaiter().GetResult());

					hold1.SetResult(true);

					pump.PumpAll();

					Assert.That(h1.GetAwaiter().GetResult(), Is.True);
					Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("B"));
					Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));

					// The canceled caller never reached the machine: the
					// same request now succeeds normally.
					var h3 = fixture.Decorator.Handle("t2", fixture.Ctx);

					pump.PumpAll();

					Assert.That(h3.GetAwaiter().GetResult(), Is.True);
					Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("C"));
				});
			}
		}

		#endregion

		#region (g) inner throws mid-transition

		[Test]
		public void InnerThrowsMidTransition_OperationReleased_MachineUsableStateConsistent()
		{
			var fixture = MachineFixture.BuildDecorated();

			fixture.States["B"].HoldEnter = MachineFixture.NewHold();
			fixture.States["B"].ThrowOnEnter = true;

			var holdB = fixture.States["B"].HoldEnter;

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				Assert.That(h1.IsCompleted, Is.False);

				// Waiter behind the failing operation.
				var h2 = fixture.Decorator.Handle("t2", fixture.Ctx);

				holdB.SetResult(true);

				pump.PumpAll();

				Assert.That(h1.IsFaulted, Is.True);
				Assert.That(
					h1.AsTask().Exception.InnerException,
					Is.InstanceOf<InvalidOperationException>());

				// The gate was released despite the throw: the waiter ran
				// and the machine stayed usable and consistent.
				Assert.That(h2.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("C"));
				Assert.That(fixture.Decorator.TransitionInProgress, Is.False);
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
			});
		}

		#endregion

		#region (h) observer callback ordering

		[Test]
		public void ObserverCallbacks_NeverInterleaveAcrossOperations_MatchOracleOrder()
		{
			var hold1 = MachineFixture.NewHold();
			var hold2 = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated(
				MachineFixture.GatedGuard(hold1),
				MachineFixture.GatedGuard(hold2));

			var observerLog = new List<string>();

			fixture.Decorator.OnCurrentStateChangeStarted
				.Subscribe<GatedState, GatedState>((previous, next) =>
					observerLog.Add($"started:{previous.Name}->{next.Name}"));

			fixture.Decorator.OnCurrentStateChangeFinished
				.Subscribe<GatedState, GatedState>((previous, next) =>
					observerLog.Add($"finished:{previous.Name}->{next.Name}"));

			fixture.Decorator.OnTransitionFired
				.Subscribe<IFSMTransition<string>>(transition =>
					observerLog.Add($"fired:{transition.TransitionID}"));

			// Oracle: the same chain run sequentially on a plain machine.
			var oracleObserverLog = new List<string>();

			var oracleStates = MachineFixture.CreateStates(new Recorder());

			var oracleMachine = MachineFixture.BuildMachine(oracleStates);

			oracleMachine.OnCurrentStateChangeStarted
				.Subscribe<GatedState, GatedState>((previous, next) =>
					oracleObserverLog.Add($"started:{previous.Name}->{next.Name}"));

			oracleMachine.OnCurrentStateChangeFinished
				.Subscribe<GatedState, GatedState>((previous, next) =>
					oracleObserverLog.Add($"finished:{previous.Name}->{next.Name}"));

			oracleMachine.OnTransitionFired
				.Subscribe<IFSMTransition<string>>(transition =>
					oracleObserverLog.Add($"fired:{transition.TransitionID}"));

			var oracleCtx = AsyncTestHelpers.CreateContext();

			AsyncTestHelpers.RunSyncDetached(async () =>
			{
				await oracleMachine.Handle("t1", oracleCtx);
				await oracleMachine.Handle("t2", oracleCtx);
			});

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				Assert.That(h1.IsCompleted, Is.False);

				var h2 = fixture.Decorator.Handle("t2", fixture.Ctx);

				hold1.SetResult(true);

				pump.PumpAll();

				hold2.SetResult(true);

				pump.PumpAll();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(h2.GetAwaiter().GetResult(), Is.True);
				Assert.That(observerLog, Is.EqualTo(oracleObserverLog));
			});
		}

		#endregion

		#region (i) completed caller flow does not bypass the gate

		[Test]
		public void CompletedCallerFlow_LaterCallsStillGoThroughGate()
		{
			var hold1 = MachineFixture.NewHold();
			var hold2 = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated(
				MachineFixture.GatedGuard(hold1),
				MachineFixture.GatedGuard(hold2));

			RunPumped(pump =>
			{
				// First operation suspends (async continuation) and then
				// completes on this flow.
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				hold1.SetResult(true);

				pump.PumpAll();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);

				// Second operation takes the gate and suspends mid-guard.
				var h2 = fixture.Decorator.Handle("t2", fixture.Ctx);

				Assert.That(h2.IsCompleted, Is.False);

				// A later call from the SAME flow as h1 must not be treated
				// as reentrant: it waits behind h2 instead of firing
				// alongside it.
				var h3 = fixture.Decorator.Handle("t3", fixture.Ctx);

				Assert.That(h3.IsCompleted, Is.False);

				hold2.SetResult(true);

				pump.PumpAll();

				Assert.That(h2.GetAwaiter().GetResult(), Is.True);
				Assert.That(h3.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("D"));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
			});
		}

		#endregion

		#region (j) ScheduledTransitions union semantic during an operation

		[Test]
		public void ScheduledTransitions_ReportsSchedulingQueuePlusInnerSnapshot()
		{
			var holdB = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated();

			fixture.States["B"].HoldEnter = holdB;

			IFSMTransitionRequest scheduled = null;

			fixture.States["B"].OnEnterBody = ctx =>
			{
				var request = fixture.Machine.PopRequest();

				request.IsEventTransition = true;
				request.TransitionKey = "t2";

				scheduled = request;

				return fixture.Decorator.ScheduleTransition(request, ctx);
			};

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				Assert.That(h1.IsCompleted, Is.False);

				// The callback handed t2 to the scheduling queue without
				// waiting for the gate, so the observer-facing property
				// reports it truthfully as pending, while the wrapped
				// machine's own queue contributes its between-operations
				// snapshot (empty here) and is never enumerated mid-drain.
				var during = fixture.Decorator.ScheduledTransitions.ToList();

				Assert.That(during.Count, Is.EqualTo(1));
				Assert.That(ReferenceEquals(during[0], scheduled), Is.True);

				holdB.SetResult(true);

				pump.PumpAll();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("C"));
				Assert.That(fixture.Decorator.ScheduledTransitions, Is.Empty);
			});
		}

		#endregion

		#region (k) reads are point-in-time during an operation

		[Test]
		public void ReadsDuringOperation_ArePointInTimeAndNeverBlock()
		{
			var holdB = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated();

			fixture.States["B"].HoldEnter = holdB;

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				Assert.That(h1.IsCompleted, Is.False);

				// Reads never wait for the gate: they return the wrapped
				// machine's in-flight values at the moment of the call.
				Assert.That(fixture.Decorator.TransitionInProgress, Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("B"));
				Assert.That(fixture.Decorator.GetState("C").Name, Is.EqualTo("C"));
				Assert.That(fixture.Decorator.AllStateKeys.Count(), Is.EqualTo(5));

				holdB.SetResult(true);

				pump.PumpAll();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.TransitionInProgress, Is.False);
			});
		}

		#endregion

		#region (l) reentrant Handle queues behind the active transition

		[Test]
		public void ReentrantHandleFromCallback_QueuesBehindActiveTransition()
		{
			var holdB = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated();

			fixture.States["B"].HoldEnter = holdB;

			fixture.States["B"].OnEnterBody = async ctx =>
			{
				await fixture.Decorator.Handle("t2", ctx);
			};

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				Assert.That(h1.IsCompleted, Is.False);

				holdB.SetResult(true);

				pump.PumpAll();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("C"));
				Assert.That(
					fixture.Recorder.StateLog,
					Is.EqualTo(new List<string> { "A.Exit", "B.Enter", "B.Exit", "C.Enter" }));
			});
		}

		#endregion

		#region (m) reentrant TransitToImmediately queues

		[Test]
		public void ReentrantTransitFromCallback_QueuesBehindActiveTransition()
		{
			var holdB = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated();

			fixture.States["B"].HoldEnter = holdB;

			fixture.States["B"].OnEnterBody = async ctx =>
			{
				await fixture.Decorator.TransitToImmediately("C", ctx);
			};

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				holdB.SetResult(true);

				pump.PumpAll();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("C"));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
			});
		}

		#endregion

		#region (n) ProcessTransitionQueue is coordinated

		[Test]
		public void ProcessTransitionQueue_WaitsBehindActiveOperation()
		{
			var hold1 = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated(
				MachineFixture.GatedGuard(hold1));

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				var h2 = fixture.Decorator.ProcessTransitionQueue(fixture.Ctx);

				// The drain request is coordinated behind the operation in
				// flight instead of running alongside it.
				Assert.That(h2.IsCompleted, Is.False);

				hold1.SetResult(true);

				pump.PumpAll();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(h2.IsCompleted, Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("B"));
			});
		}

		#endregion

		#region (q) ScheduleTransition never waits for the gate

		[Test]
		public void ScheduleTransitionWhileOperationInFlight_ReturnsImmediately_AndDrainsAfter()
		{
			var hold1 = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated(
				MachineFixture.GatedGuard(hold1));

			var request = fixture.Machine.PopRequest();

			request.IsEventTransition = true;
			request.TransitionKey = "t2";

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				var h2 = fixture.Decorator.ScheduleTransition(request, fixture.Ctx);

				// Scheduling is gate-free: the call hands the request to the
				// scheduling queue and returns even though an operation holds
				// the gate.
				Assert.That(h2.IsCompleted, Is.True);

				h2.GetAwaiter().GetResult();

				hold1.SetResult(true);

				pump.PumpAll();

				// The in-flight operation's drain picked the request up.
				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("C"));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
				Assert.That(fixture.Decorator.ScheduledTransitions, Is.Empty);
			});
		}

		#endregion

		#region (p) wrapped-machine busy rejection and residual drain

		[Test]
		public void ResidualQueue_QueueIfBusyFalseRejects_ThenDrainsOnAccept()
		{
			var fixture = MachineFixture.BuildDecorated();

			// Reach B first so the residual t2 (B -> C) is a valid queued
			// request.
			var hPre = fixture.Decorator.Handle("t1", fixture.Ctx);

			hPre.GetAwaiter().GetResult();

			var request = fixture.Machine.PopRequest();

			request.IsEventTransition = true;
			request.TransitionKey = "t2";

			// Queue without draining: the machine reports busy afterwards.
			var h0 = fixture.Decorator.ScheduleTransition(
				request,
				fixture.Ctx,
				startProcessingIfIdle: false);

			h0.GetAwaiter().GetResult();

			Assert.That(fixture.Decorator.ScheduledTransitions.Count(), Is.EqualTo(1));

			RunPumped(pump =>
			{
				// Wrapped machine reports busy: rejection semantics hold
				// even with the gate free.
				var h1 = fixture.Decorator.Handle(
					"t2",
					fixture.Ctx,
					queueIfBusy: false);

				Assert.That(h1.GetAwaiter().GetResult(), Is.False);

				var h2 = fixture.Decorator.Handle("t2", fixture.Ctx);

				pump.PumpAll();

				Assert.That(h2.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("C"));
				Assert.That(fixture.Decorator.ScheduledTransitions, Is.Empty);
			});
		}

		#endregion

		#region (o) real-thread conservation stress

		[Test]
		public void ParallelHandles_SameTransition_ExactlyOneFires()
		{
			var fixture = MachineFixture.BuildDecorated();

			const int callers = 16;

			var results = new bool[callers];

			var startBarrier = new CountdownEvent(callers);

			var threads = new Thread[callers];

			var faulted = 0;

			for (var i = 0; i < callers; i++)
			{
				var index = i;

				threads[i] = new Thread(() =>
				{
					startBarrier.Signal();

					try
					{
						startBarrier.Wait();

						results[index] = fixture.Decorator
							.Handle("t1", fixture.Ctx)
							.GetAwaiter()
							.GetResult();
					}
					catch
					{
						Interlocked.Increment(ref faulted);
					}
				});

				threads[i].IsBackground = true;

				threads[i].Start();
			}

			startBarrier.Wait();

			foreach (var thread in threads)
			{
				thread.Join();
			}

			Assert.That(faulted, Is.EqualTo(0));
			Assert.That(results.Count(r => r), Is.EqualTo(1));
			Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("B"));
			Assert.That(
				fixture.Recorder.StateLog,
				Is.EqualTo(new List<string> { "A.Exit", "B.Enter" }));
			Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
		}

		#endregion

		#region (r) EC-flowing descendant from a transition-fired observer

		[Test]
		public void EcFlowingDescendantFromTransitionFiredObserver_SerializesBehindGate()
		{
			var holdB = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated();

			fixture.States["B"].HoldEnter = holdB;

			// Oracle: the same chain run sequentially on a plain machine.
			// tX (A -> C) is evaluated against the FRESH state (B) and is
			// correctly vetoed.
			var oracle = MachineFixture.RunOracle(
				new Func<BaseStateMachine<string, GatedState>, AsyncExecutionContext, ValueTask<bool>>[]
				{
					(m, ctx) => m.Handle("t1", ctx),
					(m, ctx) => m.Handle("tX", ctx),
				});

			var entered = new ManualResetEventSlim(false);

			var done = new ManualResetEventSlim(false);

			var descendantResult = true;

			// OnTransitionFired publishes before the transition executes,
			// while the wrapped machine still reports idle. The subscriber
			// dispatches a thread-pool descendant that flows the operation's
			// execution context; the descendant must NOT be treated as part
			// of the operation's own dispatch — it waits behind the gate.
			fixture.Decorator.OnTransitionFired
				.Subscribe<IFSMTransition<string>>(transition =>
				{
					_ = Task.Run(() =>
					{
						entered.Set();

						descendantResult = fixture.Decorator
							.Handle("tX", fixture.Ctx)
							.GetAwaiter()
							.GetResult();

						done.Set();
					});
				});

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				entered.Wait();

				Assert.That(h1.IsCompleted, Is.False);

				holdB.SetResult(true);

				pump.PumpAll();

				done.Wait();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(descendantResult, Is.False);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo(oracle.Final));
				Assert.That(fixture.Recorder.StateLog, Is.EqualTo(oracle.Log));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
			});
		}

		#endregion

		#region (s) non-EC-flowing descendant (new thread) from an observer

		[Test]
		public void ThreadDescendantFromTransitionFiredObserver_SerializesBehindGate()
		{
			var holdB = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated();

			fixture.States["B"].HoldEnter = holdB;

			var oracle = MachineFixture.RunOracle(
				new Func<BaseStateMachine<string, GatedState>, AsyncExecutionContext, ValueTask<bool>>[]
				{
					(m, ctx) => m.Handle("t1", ctx),
					(m, ctx) => m.Handle("tX", ctx),
				});

			var entered = new ManualResetEventSlim(false);

			var done = new ManualResetEventSlim(false);

			var descendantResult = true;

			fixture.Decorator.OnTransitionFired
				.Subscribe<IFSMTransition<string>>(transition =>
				{
					var thread = new Thread(() =>
					{
						entered.Set();

						descendantResult = fixture.Decorator
							.Handle("tX", fixture.Ctx)
							.GetAwaiter()
							.GetResult();

						done.Set();
					});

					thread.IsBackground = true;

					thread.Start();
				});

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				entered.Wait();

				Assert.That(h1.IsCompleted, Is.False);

				holdB.SetResult(true);

				pump.PumpAll();

				done.Wait();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(descendantResult, Is.False);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo(oracle.Final));
				Assert.That(fixture.Recorder.StateLog, Is.EqualTo(oracle.Log));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
			});
		}

		#endregion

		#region (t) blocking joins from off-stack threads

		[Test]
		public void OffStackJoinsOnDispatchedCallers_CompleteSafelyWithoutDeadlock()
		{
			var holdB = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated();

			fixture.States["B"].HoldEnter = holdB;

			var oracle = MachineFixture.RunOracle(
				new Func<BaseStateMachine<string, GatedState>, AsyncExecutionContext, ValueTask<bool>>[]
				{
					(m, ctx) => m.Handle("t1", ctx),
					(m, ctx) => m.Handle("tX", ctx),
				});

			var entered = new ManualResetEventSlim(false);

			var dispatched = new ManualResetEventSlim(false);

			var joinDone = new ManualResetEventSlim(false);

			Task<bool> ecTask = null;

			var ecJoined = true;

			var directJoined = true;

			fixture.Decorator.OnTransitionFired
				.Subscribe<IFSMTransition<string>>(_ =>
				{
					ecTask = Task.Run(() =>
					{
						entered.Set();

						return fixture.Decorator
							.Handle("tX", fixture.Ctx)
							.GetAwaiter()
							.GetResult();
					});

					dispatched.Set();
				});

			// The joiner blocks OUTSIDE the operation's own stack: joining a
			// dispatched caller (execution-context flowing) and issuing its
			// own call (non-flowing thread) are both safe — the gate
			// serializes them behind the operation in flight.
			var joiner = new Thread(() =>
			{
				dispatched.Wait();

				ecJoined = ecTask.GetAwaiter().GetResult();

				directJoined = fixture.Decorator
					.Handle("tX", fixture.Ctx)
					.GetAwaiter()
					.GetResult();

				joinDone.Set();
			});

			joiner.IsBackground = true;

			RunPumped(pump =>
			{
				joiner.Start();

				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				entered.Wait();

				Assert.That(h1.IsCompleted, Is.False);

				holdB.SetResult(true);

				pump.PumpAll();

				joinDone.Wait();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(ecJoined, Is.False);
				Assert.That(directJoined, Is.False);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo(oracle.Final));
				Assert.That(fixture.Recorder.StateLog, Is.EqualTo(oracle.Log));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
			});
		}

		#endregion

		#region (v) inline schedule from the transition-fired window

		[Test]
		public void TransitionFiredObserverSchedule_SerializedAfterOperation_NotInlineDrain()
		{
			var fixture = MachineFixture.BuildDecorated();

			// The observer runs while the machine reports idle (before the
			// transition executes). Its schedule call must NOT reach the
			// wrapped machine inline — that would drain the queue before the
			// transition fires. It waits behind the gate and is applied by
			// its own operation after the one in flight.
			fixture.Decorator.OnTransitionFired
				.Subscribe<IFSMTransition<string>>(transition =>
				{
					var request = fixture.Machine.PopRequest();

					request.IsEventTransition = true;
					request.TransitionKey = "t2";

					_ = fixture.Decorator.ScheduleTransition(
						request,
						fixture.Ctx);
				});

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				pump.PumpAll();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("C"));
				Assert.That(
					fixture.Recorder.StateLog,
					Is.EqualTo(new List<string> { "A.Exit", "B.Enter", "B.Exit", "C.Enter" }));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
			});
		}

		#endregion

		#region (w) async guard then callback schedule: gate-free scheduling

		[Test]
		public void AsyncGuardThenCallbackSchedule_CompletesAndDrainsToOracle()
		{
			var holdGuard = MachineFixture.NewInlineHold();

			var fixture = MachineFixture.BuildDecorated(
				MachineFixture.GatedGuard(holdGuard));

			fixture.States["B"].OnEnterBody = ctx =>
			{
				var request = fixture.Machine.PopRequest();

				request.IsEventTransition = true;
				request.TransitionKey = "t2";

				return fixture.Decorator.ScheduleTransition(request, ctx);
			};

			var oracle = MachineFixture.RunOracle(
				new Func<BaseStateMachine<string, GatedState>, AsyncExecutionContext, ValueTask<bool>>[]
				{
					(m, ctx) => m.Handle("t1", ctx),
					(m, ctx) => m.Handle("t2", ctx),
				});

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				// Suspended inside t1's async guard: the operation holds the
				// gate and its synchronous window has closed.
				Assert.That(h1.IsCompleted, Is.False);

				holdGuard.SetResult(true);

				pump.PumpAll();

				// B.EnterState runs after that suspension. Its schedule call
				// must not wait on the gate this very operation holds.
				Assert.That(h1.IsCompleted, Is.True);
				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo(oracle.Final));
				Assert.That(fixture.Recorder.StateLog, Is.EqualTo(oracle.Log));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
				Assert.That(fixture.Decorator.ScheduledTransitions, Is.Empty);
			});
		}

		#endregion

		#region (x) EC-flowing descendant schedule from the transition-fired window

		[Test]
		public void EcFlowingDescendantSchedule_FromTransitionFiredWindow_DrainsSerialized()
		{
			var holdB = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated();

			fixture.States["B"].HoldEnter = holdB;

			var oracle = MachineFixture.RunOracle(
				new Func<BaseStateMachine<string, GatedState>, AsyncExecutionContext, ValueTask<bool>>[]
				{
					(m, ctx) => m.Handle("t1", ctx),
					(m, ctx) => m.Handle("t2", ctx),
				});

			var entered = new ManualResetEventSlim(false);

			var enqueued = new ManualResetEventSlim(false);

			// The observer publishes for every fired transition, including
			// the drained follow-up, so the descendant is dispatched once.
			var dispatched = 0;

			fixture.Decorator.OnTransitionFired
				.Subscribe<IFSMTransition<string>>(transition =>
				{
					if (Interlocked.Exchange(ref dispatched, 1) != 0)
					{
						return;
					}

					var request = fixture.Machine.PopRequest();

					request.IsEventTransition = true;
					request.TransitionKey = "t2";

					_ = Task.Run(async () =>
					{
						entered.Set();

						await fixture.Decorator.ScheduleTransition(
							request,
							fixture.Ctx);

						enqueued.Set();
					});
				});

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				// Liveness bounds only: they turn a scheduling call that
				// wrongly waits for the gate into a reported failure. The
				// enqueue is ordered ahead of the release below, so the
				// serialized outcome itself is timing-independent.
				Assert.That(entered.Wait(DescendantBoundMs), Is.True,
					"descendant never ran");

				Assert.That(enqueued.Wait(DescendantBoundMs), Is.True,
					"scheduling call waited for the operation gate");

				holdB.SetResult(true);

				pump.PumpAll();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo(oracle.Final));
				Assert.That(fixture.Recorder.StateLog, Is.EqualTo(oracle.Log));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
				Assert.That(fixture.Decorator.ScheduledTransitions, Is.Empty);
			});
		}

		#endregion

		#region (y) non-EC-flowing descendant schedule (new thread)

		[Test]
		public void ThreadDescendantSchedule_FromTransitionFiredWindow_DrainsSerialized()
		{
			var holdB = MachineFixture.NewHold();

			var fixture = MachineFixture.BuildDecorated();

			fixture.States["B"].HoldEnter = holdB;

			var oracle = MachineFixture.RunOracle(
				new Func<BaseStateMachine<string, GatedState>, AsyncExecutionContext, ValueTask<bool>>[]
				{
					(m, ctx) => m.Handle("t1", ctx),
					(m, ctx) => m.Handle("t2", ctx),
				});

			var entered = new ManualResetEventSlim(false);

			var enqueued = new ManualResetEventSlim(false);

			// The observer publishes for every fired transition, including
			// the drained follow-up, so the descendant is dispatched once.
			var dispatched = 0;

			fixture.Decorator.OnTransitionFired
				.Subscribe<IFSMTransition<string>>(transition =>
				{
					if (Interlocked.Exchange(ref dispatched, 1) != 0)
					{
						return;
					}

					var request = fixture.Machine.PopRequest();

					request.IsEventTransition = true;
					request.TransitionKey = "t2";

					var thread = new Thread(() =>
					{
						entered.Set();

						fixture.Decorator.ScheduleTransition(
							request,
							fixture.Ctx)
							.GetAwaiter()
							.GetResult();

						enqueued.Set();
					});

					thread.IsBackground = true;

					thread.Start();
				});

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				Assert.That(entered.Wait(DescendantBoundMs), Is.True,
					"descendant never ran");

				Assert.That(enqueued.Wait(DescendantBoundMs), Is.True,
					"scheduling call waited for the operation gate");

				holdB.SetResult(true);

				pump.PumpAll();

				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo(oracle.Final));
				Assert.That(fixture.Recorder.StateLog, Is.EqualTo(oracle.Log));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
				Assert.That(fixture.Decorator.ScheduledTransitions, Is.Empty);
			});
		}

		#endregion

		#region (z) mixed-source conservation and arrival order

		[Test]
		public void MixedSourceRequests_EachAppliedOnceInArrivalOrder()
		{
			var holdC = MachineFixture.NewInlineHold();
			var holdD = MachineFixture.NewInlineHold();

			var fixture = MachineFixture.BuildDecorated();

			// Source 2: a synchronous state callback at a busy point.
			fixture.States["B"].OnEnterBody = ctx =>
			{
				var request = fixture.Machine.PopRequest();

				request.IsEventTransition = true;
				request.TransitionKey = "t2";

				return fixture.Decorator.ScheduleTransition(request, ctx);
			};

			// Source 3: a callback continuation after it has suspended.
			fixture.States["C"].OnEnterBody = async ctx =>
			{
				await holdC.Task;

				var request = fixture.Machine.PopRequest();

				request.IsEventTransition = true;
				request.TransitionKey = "t3";

				await fixture.Decorator.ScheduleTransition(request, ctx);
			};

			// Source 4: a descendant on a foreign thread.
			var entered = new ManualResetEventSlim(false);

			var enqueued = new ManualResetEventSlim(false);

			fixture.States["D"].HoldEnter = holdD;

			fixture.States["D"].OnEnterBody = ctx =>
			{
				var request = fixture.Machine.PopRequest();

				request.IsEventTransition = true;
				request.TransitionKey = "t4";

				_ = Task.Run(async () =>
				{
					entered.Set();

					await fixture.Decorator.ScheduleTransition(
						request,
						fixture.Ctx);

					enqueued.Set();
				});

				return default;
			};

			// Source 1 is the ordinary gate-serialized caller: Handle("t1").
			var oracle = MachineFixture.RunOracle(
				new Func<BaseStateMachine<string, GatedState>, AsyncExecutionContext, ValueTask<bool>>[]
				{
					(m, ctx) => m.Handle("t1", ctx),
					(m, ctx) => m.Handle("t2", ctx),
					(m, ctx) => m.Handle("t3", ctx),
					(m, ctx) => m.Handle("t4", ctx),
				});

			RunPumped(pump =>
			{
				var h1 = fixture.Decorator.Handle("t1", fixture.Ctx);

				Assert.That(h1.IsCompleted, Is.False);

				holdC.SetResult(true);

				pump.PumpAll();

				Assert.That(entered.Wait(DescendantBoundMs), Is.True,
					"descendant never ran");

				Assert.That(enqueued.Wait(DescendantBoundMs), Is.True,
					"scheduling call waited for the operation gate");

				holdD.SetResult(true);

				pump.PumpAll();

				// Every request applied exactly once, in arrival order: the
				// state-phase log equals the serialized reference log.
				Assert.That(h1.GetAwaiter().GetResult(), Is.True);
				Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo(oracle.Final));
				Assert.That(fixture.Recorder.StateLog, Is.EqualTo(oracle.Log));
				Assert.That(fixture.Recorder.StateLog.Count, Is.EqualTo(8));
				Assert.That(fixture.Recorder.MaxDepth, Is.EqualTo(1));
				Assert.That(fixture.Decorator.ScheduledTransitions, Is.Empty);
			});
		}

		#endregion

		#region (aa) schedule accepted with a suppressed drain

		[Test]
		public void ScheduledTransitions_QueuedWithSuppressedDrain_StaysPendingUntilExplicitDrain()
		{
			var fixture = MachineFixture.BuildDecorated();

			var request = fixture.Machine.PopRequest();

			request.IsEventTransition = true;
			request.TransitionKey = "t1";

			var h0 = fixture.Decorator.ScheduleTransition(
				request,
				fixture.Ctx,
				startProcessingIfIdle: false);

			Assert.That(h0.IsCompleted, Is.True);

			h0.GetAwaiter().GetResult();

			// Truthfully reported as pending; nothing was applied and no
			// drain was triggered.
			var pending = fixture.Decorator.ScheduledTransitions.ToList();

			Assert.That(pending.Count, Is.EqualTo(1));
			Assert.That(ReferenceEquals(pending[0], request), Is.True);
			Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("A"));

			fixture.Decorator.ProcessTransitionQueue(fixture.Ctx)
				.GetAwaiter()
				.GetResult();

			Assert.That(fixture.Decorator.CurrentState.Name, Is.EqualTo("B"));
			Assert.That(fixture.Decorator.ScheduledTransitions, Is.Empty);
		}

		#endregion

		#region (ab) void overload: pre-move drain throw leaves no stale recognition

		[Test]
		public void ProcessTransitionQueue_PreMoveDrainThrows_NoStaleRecognition_SerializeMarker()
		{
			var machine = new ScriptedMachine
			{
				TransitionInProgressValue = true,
			};

			var decorator =
				new ConcurrentStateMachineDecorator<string, GatedState>(machine);

			var ctx = AsyncTestHelpers.CreateContext();

			// Poison the pre-move: the first queued request makes the
			// wrapped machine's drain throw before the void overload has
			// done any other work.
			var poison = new TransitionRequest(null, null);

			machine.ThrowOnSchedule = poison;

			decorator
				.ScheduleTransition(poison, ctx, startProcessingIfIdle: false)
				.GetAwaiter()
				.GetResult();

			var request = decorator.ProcessTransitionQueue(ctx);

			Assert.That(request.IsCompleted, Is.True);
			Assert.Throws<InvalidOperationException>(
				() => request.GetAwaiter().GetResult());

			// The throw must not leave a stale recognition behind. A marker
			// queued for the next move discriminates the two paths a
			// same-thread call can take: the serialized path acquires the
			// gate and moves the marker into the wrapped machine, while a
			// stale recognition would delegate and skip the move entirely.
			var marker = new TransitionRequest(null, null);

			decorator
				.ScheduleTransition(marker, ctx, startProcessingIfIdle: false)
				.GetAwaiter()
				.GetResult();

			var probe = decorator.Handle("probe", ctx);

			Assert.That(probe.IsCompleted, Is.True);
			Assert.That(probe.GetAwaiter().GetResult(), Is.True);

			Assert.That(machine.Drains, Does.Contain(marker));
			Assert.That(machine.Drains.Count, Is.EqualTo(1));
			Assert.That(machine.Calls, Does.Contain("Handle:probe"));
		}

		#endregion

		#region (ac) void overload: same-thread caller during pre-move suspension

		[Test]
		public void ProcessTransitionQueue_SameThreadCallerDuringPreMoveSuspension_SerializedNotDelegated()
		{
			var hold = MachineFixture.NewInlineHold();

			var machine = new ScriptedMachine
			{
				TransitionInProgressValue = true,
				HoldSchedule = hold,
			};

			var decorator =
				new ConcurrentStateMachineDecorator<string, GatedState>(machine);

			RunPumped(pump =>
			{
				var ctx = AsyncTestHelpers.CreateContext();

				var request = new TransitionRequest(null, null);

				decorator
					.ScheduleTransition(request, ctx, startProcessingIfIdle: false)
					.GetAwaiter()
					.GetResult();

				// The void overload's pre-move suspends inside the wrapped
				// drain. Its recognition window must already be closed, so
				// the call is still in flight.
				var drain = decorator.ProcessTransitionQueue(ctx);

				Assert.That(drain.IsCompleted, Is.False);

				// An unrelated same-thread caller arriving during that
				// suspension must wait behind the gate. With a stale window
				// it is misrecognized as the operation's own dispatch and
				// delegated to the wrapped machine, which reports busy and
				// silently ignores the drain.
				var probe = decorator.ProcessTransitionQueue(ctx);

				Assert.That(probe.IsCompleted, Is.False,
					"same-thread caller was delegated instead of serialized");

				hold.SetResult(true);

				pump.PumpAll();

				Assert.That(drain.IsCompleted, Is.True);
				Assert.That(probe.IsCompleted, Is.True);

				// Both drains ran, one after the other, never overlapping.
				Assert.That(
					machine.Calls.FindAll(call => call == "ProcessTransitionQueue").Count,
					Is.EqualTo(2));
			});
		}

		#endregion
	}
}
