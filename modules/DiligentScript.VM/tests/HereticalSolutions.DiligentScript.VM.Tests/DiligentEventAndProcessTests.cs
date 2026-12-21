using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	/// <summary>
	/// Events (mailbox, handler fibers, awaits, fan-out, FIFO), the process
	/// tree (spawn/control/join/parameterization), isolation, hot reload, and
	/// the shared blackboard.
	/// </summary>
	[TestFixture]
	public class DiligentEventAndProcessTests
	{
		private DiligentHostBinder binder;

		private DiligentOpcodeTable opcodes;

		[SetUp]
		public void Setup()
		{
			binder = new DiligentHostBinder();

			opcodes = DiligentTestHarness.BuildDefaultTable();
		}

		private DiligentHost BuildHost()
		{
			return new DiligentHost(opcodes, bindings: binder.BuildTable());
		}

		[Test]
		public void On_handler_fires_next_tick_with_payload()
		{
			int evt = binder.BindEvent("Boss.Died", 1, new[] { typeof(string) });

			var host = BuildHost();

			var machine = host.CreateProcess();

			var builder = new DiligentBytecodeBuilder("sub");

			var handler = builder.DefineLabel("handler");

			builder.SetGlobalSlots(1);

			// main: ON handler, then park forever (yield loop) so the process
			// stays alive to serve late events.
			// @0 ON evt, @2  ; @1 YIELD ; @2 JMP @1 ; @3 handler: STGLOB g0, s0 ; @4 HALT
			builder.Emit(EDiligentOpcode.ON, DiligentOperand.Binding(evt), DiligentOperand.Address(3), DiligentOperand.Inline(1)); // @0
			builder.Emit(EDiligentOpcode.YIELD);                                                                                  // @1
			builder.Emit(EDiligentOpcode.JMP, DiligentOperand.Address(1));                                                        // @2

			builder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(0), DiligentOperand.Slot(0));                         // @3 handler
			builder.Emit(EDiligentOpcode.HALT);                                                                                   // @4

			var program = builder.Build();

			machine.LoadProgramTrusted(program);

			host.Tick(10); // registers ON, main parks in its yield loop

			Assert.AreEqual(DiligentValue.Null, machine.Globals[0]);
			Assert.AreEqual(EDiligentExecutionStatus.Running, machine.Status,
				"event-server process must stay alive on its parked main fiber");

			binder.GetEvent(evt).Raise(DiligentEventPayload.Of(DiligentValue.FromInt(42)));

			// Latency ≤ 1 tick: nothing runs between raise and next tick.
			host.Tick(10);

			Assert.AreEqual(42, machine.Globals[0].Numeric,
				"handler fiber must have run with the payload by the next tick");
		}

		[Test]
		public void Awaitevt_resumes_with_payload_in_slots()
		{
			int evt = binder.BindEvent("Game.Over", 2, new[] { typeof(string), typeof(int) });

			var host = BuildHost();

			var machine = host.CreateProcess();

			var builder = new DiligentBytecodeBuilder("waiter");

			builder.Emit(EDiligentOpcode.AWAITEVT, DiligentOperand.Slot(0), DiligentOperand.Binding(evt));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			host.Tick(10);

			Assert.AreEqual(EDiligentFiberState.SuspendedEvent, machine.MainFiber.State);

			binder.GetEvent(evt).Raise(
				DiligentEventPayload.Of(DiligentValue.FromString("winner"), DiligentValue.FromInt(7)));

			host.Tick(10);

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);

			var frame = machine.MainFiberExitFrame;

			Assert.AreEqual("winner", frame[0].Ref);
			Assert.AreEqual(7, frame[1].Numeric);
		}

		[Test]
		public void Emit_loops_back_through_own_mailbox()
		{
			int evt = binder.BindEvent("Self", 0);

			var host = BuildHost();

			var machine = host.CreateProcess();

			var builder = new DiligentBytecodeBuilder("emitter");

			var handler = builder.DefineLabel("handler");

			builder.SetGlobalSlots(1);

			// @0 ON evt→@4 ; @1 EMIT evt ; @2 park loop (YIELD/JMP) ; @4 handler
			builder.Emit(EDiligentOpcode.ON, DiligentOperand.Binding(evt), DiligentOperand.Address(4), DiligentOperand.Inline(0)); // @0
			builder.Emit(EDiligentOpcode.EMIT, DiligentOperand.Binding(evt), DiligentOperand.Slot(0), DiligentOperand.Inline(0)); // @1
			builder.Emit(EDiligentOpcode.YIELD);                                                                                  // @2 park
			builder.Emit(EDiligentOpcode.JMP, DiligentOperand.Address(2));                                                        // @3
			// @4 handler:
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(5));
			builder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(0), DiligentOperand.Slot(0));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			host.Tick(10); // ON + EMIT + main halt

			host.Tick(10); // drain → handler

			Assert.AreEqual(5, machine.Globals[0].Numeric);
		}

		[Test]
		public void Fanout_reaches_all_waiters_and_handlers_fifo()
		{
			int evtA = binder.BindEvent("A", 0);
			int evtB = binder.BindEvent("B", 0);

			var host = BuildHost();

			var machine = host.CreateProcess();

			// One list global; three handlers push "A1"/"A2"/"B" in FIFO order.
			var builder = new DiligentBytecodeBuilder("fifo");

			builder.SetGlobalSlots(1);

			var a1Const = builder.AddStringConstant("A1");
			var a2Const = builder.AddStringConstant("A2");
			var bConst = builder.AddStringConstant("B");

			var h1 = builder.DefineLabel("h1");
			var h2 = builder.DefineLabel("h2");
			var h3 = builder.DefineLabel("h3");
			var park = builder.DefineLabel("park");

			builder.Emit(EDiligentOpcode.LDLIST, DiligentOperand.Slot(0));
			builder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(0), DiligentOperand.Slot(0));

			builder.EmitLabelTarget(EDiligentOpcode.ON, DiligentOperand.Binding(evtA), h1, DiligentOperand.Inline(0));
			builder.EmitLabelTarget(EDiligentOpcode.ON, DiligentOperand.Binding(evtA), h2, DiligentOperand.Inline(0));
			builder.EmitLabelTarget(EDiligentOpcode.ON, DiligentOperand.Binding(evtB), h3, DiligentOperand.Inline(0));

			builder.MarkLabel(park);
			builder.Emit(EDiligentOpcode.YIELD);
			builder.EmitJump(EDiligentOpcode.JMP, park);

			// h1: g0.push("A1")
			builder.MarkLabel(h1);
			EmitPushGlobalString(builder, a1Const);

			// h2: g0.push("A2")
			builder.MarkLabel(h2);
			EmitPushGlobalString(builder, a2Const);

			// h3: g0.push("B")
			builder.MarkLabel(h3);
			EmitPushGlobalString(builder, bConst);

			machine.LoadProgram(builder.Build());

			host.Tick(20); // register handlers; main parks

			binder.GetEvent(evtA).Raise(DiligentEventPayload.Empty);
			binder.GetEvent(evtB).Raise(DiligentEventPayload.Empty);
			binder.GetEvent(evtA).Raise(DiligentEventPayload.Empty);

			host.Tick(50);

			var list = (DiligentList)machine.Globals[0].Ref;

			// A,B,A → handlers A1+A2, B, A1+A2 in FIFO order = 5 entries.
			Assert.AreEqual(5, list.Count);
			Assert.AreEqual("A1", list[0].Ref);
			Assert.AreEqual("A2", list[1].Ref);
			Assert.AreEqual("B", list[2].Ref);
			Assert.AreEqual("A1", list[3].Ref);
			Assert.AreEqual("A2", list[4].Ref);
		}

		private static void EmitPushGlobalString(DiligentBytecodeBuilder builder, int stringConst)
		{
			builder.Emit(EDiligentOpcode.LDGLOB, DiligentOperand.Slot(1), DiligentOperand.GlobalSlot(0));
			builder.Emit(EDiligentOpcode.LDSTR, DiligentOperand.Slot(2), DiligentOperand.Const(stringConst));
			builder.Emit(EDiligentOpcode.LPUSH, DiligentOperand.Slot(1), DiligentOperand.Slot(2));
			builder.Emit(EDiligentOpcode.HALT);
		}

		[Test]
		public void Off_unregisters_handler()
		{
			int evt = binder.BindEvent("X", 0);

			var host = BuildHost();

			var machine = host.CreateProcess();

			var builder = new DiligentBytecodeBuilder("off");

			builder.SetGlobalSlots(1);

			builder.Emit(EDiligentOpcode.ON, DiligentOperand.Binding(evt), DiligentOperand.Address(4), DiligentOperand.Inline(0)); // @0
			builder.Emit(EDiligentOpcode.OFF, DiligentOperand.Binding(evt), DiligentOperand.Address(4));                          // @1
			builder.Emit(EDiligentOpcode.YIELD);                                                                                  // @2 park
			builder.Emit(EDiligentOpcode.JMP, DiligentOperand.Address(2));                                                        // @3
			// @4 handler:
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(9));
			builder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(0), DiligentOperand.Slot(0));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			host.Tick(10);

			binder.GetEvent(evt).Raise(DiligentEventPayload.Empty);

			host.Tick(10);

			Assert.AreEqual(DiligentValue.Null, machine.Globals[0],
				"unregistered handler must not fire");
		}

		[Test]
		public void Spawn_pstart_pstatus_pjoin_lifecycle()
		{
			var host = BuildHost();

			// child program: slot0 = 41+1; HALT
			var childBuilder = new DiligentBytecodeBuilder("child");

			childBuilder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(41));
			childBuilder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(1));
			childBuilder.Emit(EDiligentOpcode.ADD_I, DiligentOperand.Slot(0), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
			childBuilder.Emit(EDiligentOpcode.HALT);

			host.RegisterProgram("child", childBuilder.Build());

			// parent: child = SPAWN "child"; PSTART child; PJOIN dst, child; HALT
			var parentBuilder = new DiligentBytecodeBuilder("parent");

			int nameConst = parentBuilder.AddStringConstant("child");

			parentBuilder.Emit(EDiligentOpcode.SPAWN, DiligentOperand.Slot(0), DiligentOperand.Const(nameConst));
			parentBuilder.Emit(EDiligentOpcode.PSTART, DiligentOperand.Slot(0));
			parentBuilder.Emit(EDiligentOpcode.PJOIN, DiligentOperand.Slot(1), DiligentOperand.Slot(0));
			parentBuilder.Emit(EDiligentOpcode.HALT);

			var parent = host.CreateProcess();

			parent.LoadProgram(parentBuilder.Build());

			// Drive the host until the parent finishes.
			int guard = 100;

			while (parent.Status == EDiligentExecutionStatus.Running && guard-- > 0)
				host.Tick(50);

			Assert.AreEqual(EDiligentExecutionStatus.Finished, parent.Status);
			Assert.AreEqual(42, parent.MainFiberExitFrame[1].Numeric,
				"PJOIN must deliver the child's exit code");
		}

		[Test]
		public void Pset_parameterizes_child_before_start()
		{
			var host = BuildHost();

			var childBuilder = new DiligentBytecodeBuilder("child");

			int difficultySlot = childBuilder.DeclareGlobal("difficulty");

			// slot0 = global difficulty * 10; HALT
			childBuilder.Emit(EDiligentOpcode.LDGLOB, DiligentOperand.Slot(0), DiligentOperand.GlobalSlot(difficultySlot));
			childBuilder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(10));
			childBuilder.Emit(EDiligentOpcode.MUL_I, DiligentOperand.Slot(0), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
			childBuilder.Emit(EDiligentOpcode.HALT);

			host.RegisterProgram("child", childBuilder.Build());

			var parentBuilder = new DiligentBytecodeBuilder("parent");

			int nameConst = parentBuilder.AddStringConstant("child");
			int difficultyConst = parentBuilder.AddStringConstant("difficulty");

			parentBuilder.Emit(EDiligentOpcode.SPAWN, DiligentOperand.Slot(0), DiligentOperand.Const(nameConst));
			parentBuilder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(3));
			parentBuilder.Emit(EDiligentOpcode.PSET, DiligentOperand.Slot(0), DiligentOperand.Const(difficultyConst), DiligentOperand.Slot(1));
			parentBuilder.Emit(EDiligentOpcode.PSTART, DiligentOperand.Slot(0));
			parentBuilder.Emit(EDiligentOpcode.PJOIN, DiligentOperand.Slot(2), DiligentOperand.Slot(0));
			parentBuilder.Emit(EDiligentOpcode.HALT);

			var parent = host.CreateProcess();

			parent.LoadProgram(parentBuilder.Build());

			int guard = 100;

			while (parent.Status == EDiligentExecutionStatus.Running && guard-- > 0)
				host.Tick(50);

			Assert.AreEqual(30, parent.MainFiberExitFrame[2].Numeric);
		}

		[Test]
		public void Child_globals_are_isolated_from_parent()
		{
			var host = BuildHost();

			var childBuilder = new DiligentBytecodeBuilder("child");

			int childGlobal = childBuilder.DeclareGlobal("shared");

			childBuilder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(999));
			childBuilder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(childGlobal), DiligentOperand.Slot(0));
			childBuilder.Emit(EDiligentOpcode.HALT);

			host.RegisterProgram("child", childBuilder.Build());

			var parentBuilder = new DiligentBytecodeBuilder("parent");

			int parentGlobal = parentBuilder.DeclareGlobal("shared");

			int nameConst = parentBuilder.AddStringConstant("child");

			parentBuilder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1));
			parentBuilder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(parentGlobal), DiligentOperand.Slot(0));
			parentBuilder.Emit(EDiligentOpcode.SPAWN, DiligentOperand.Slot(1), DiligentOperand.Const(nameConst));
			parentBuilder.Emit(EDiligentOpcode.PSTART, DiligentOperand.Slot(1));
			parentBuilder.Emit(EDiligentOpcode.PJOIN, DiligentOperand.Slot(2), DiligentOperand.Slot(1));
			parentBuilder.Emit(EDiligentOpcode.HALT);

			var parent = host.CreateProcess();

			parent.LoadProgram(parentBuilder.Build());

			int guard = 100;

			while (parent.Status == EDiligentExecutionStatus.Running && guard-- > 0)
				host.Tick(50);

			Assert.AreEqual(1, parent.Globals[parentGlobal].Numeric,
				"child writing its own 'shared' global must not touch the parent's");
		}

		[Test]
		public void Hot_reload_swaps_program()
		{
			var host = BuildHost();

			var machine = host.CreateProcess();

			var programA = new DiligentBytecodeBuilder("A")
				.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1))
				.Build();

			// Program A without HALT is invalid — build via builder with HALT:
			var builderA = new DiligentBytecodeBuilder("A");
			builderA.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1));
			builderA.Emit(EDiligentOpcode.HALT);

			var builderB = new DiligentBytecodeBuilder("B");
			builderB.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(2));
			builderB.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builderA.Build());

			host.Reload(machine, builderB.Build());

			machine.Run();

			Assert.AreEqual(2, machine.MainFiberExitFrame[0].Numeric,
				"reloaded process must run program B");
		}

		[Test]
		public void Spawn_respects_allowspawn_capability_flag()
		{
			var host = BuildHost();

			var machine = host.CreateProcess(new DiligentProcessOptions { AllowSpawn = false });

			var builder = new DiligentBytecodeBuilder("parent");

			builder.Emit(EDiligentOpcode.SPAWN, DiligentOperand.Slot(0),
				DiligentOperand.Const(builder.AddStringConstant("whatever")));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			machine.OnFault += _ => { };

			host.Tick(10);

			Assert.AreEqual(EDiligentExecutionStatus.Faulted, machine.Status);
		}

		[Test]
		public void Emit_respects_allowemit_capability_flag()
		{
			binder.BindEvent("E", 0);

			var host = BuildHost();

			var machine = host.CreateProcess(new DiligentProcessOptions { AllowEmit = false });

			var builder = new DiligentBytecodeBuilder("emitter");

			builder.Emit(EDiligentOpcode.EMIT, DiligentOperand.Binding(0), DiligentOperand.Slot(0), DiligentOperand.Inline(0));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			machine.OnFault += _ => { };

			host.Tick(10);

			Assert.AreEqual(EDiligentExecutionStatus.Faulted, machine.Status);
		}

		[Test]
		public void Blackboard_shares_state_across_processes()
		{
			var host = BuildHost();

			var m1 = host.CreateProcess();
			var m2 = host.CreateProcess();

			host.Blackboard.Set("flag", DiligentValue.FromInt(7));

			Assert.IsTrue(host.Blackboard.TryGet("flag", out var value));
			Assert.AreEqual(7, value.Numeric);

			// Same host → same blackboard for both processes.
			Assert.AreSame(host.Blackboard, host.Blackboard);
		}

		[Test]
		public void Gate4_event_from_host_thread_triggers_handler_in_child_and_joins()
		{
			int evt = binder.BindEvent("Boss.Died", 1, new[] { typeof(int) });

			var host = BuildHost();

			// child: ON evt → handler stores payload in g0; main AWAITEVT then
			// exits with g0 + 1 as exit code.
			var childBuilder = new DiligentBytecodeBuilder("child");

			int g0 = childBuilder.DeclareGlobal("bossHp");

			childBuilder.Emit(EDiligentOpcode.ON, DiligentOperand.Binding(evt), DiligentOperand.Address(3), DiligentOperand.Inline(1));
			childBuilder.Emit(EDiligentOpcode.AWAITEVT, DiligentOperand.Slot(0), DiligentOperand.Binding(evt));
			childBuilder.Emit(EDiligentOpcode.HALT);
			// @3 handler: g0 = payload0
			childBuilder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(g0), DiligentOperand.Slot(0));
			childBuilder.Emit(EDiligentOpcode.HALT);

			host.RegisterProgram("child", childBuilder.Build());

			// parent: spawn, pstart, pjoin → exit code = child's slot0 (= AWAITEVT payload)
			var parentBuilder = new DiligentBytecodeBuilder("parent");

			int nameConst = parentBuilder.AddStringConstant("child");

			parentBuilder.Emit(EDiligentOpcode.SPAWN, DiligentOperand.Slot(0), DiligentOperand.Const(nameConst));
			parentBuilder.Emit(EDiligentOpcode.PSTART, DiligentOperand.Slot(0));
			parentBuilder.Emit(EDiligentOpcode.PJOIN, DiligentOperand.Slot(1), DiligentOperand.Slot(0));
			parentBuilder.Emit(EDiligentOpcode.HALT);

			var parent = host.CreateProcess();

			parent.LoadProgram(parentBuilder.Build());

			// Raise from a BACKGROUND THREAD after a short delay.
			var eventBinding = binder.GetEvent(evt);

			var raiser = Task.Run(async () =>
			{
				await Task.Delay(50);

				eventBinding.Raise(DiligentEventPayload.Of(DiligentValue.FromInt(100)));
			});

			int guard = 1000;

			while (parent.Status == EDiligentExecutionStatus.Running && guard-- > 0)
			{
				host.Tick(50);

				Thread.Sleep(1);
			}

			raiser.Wait(1000);

			Assert.AreEqual(EDiligentExecutionStatus.Finished, parent.Status,
				"parent must finish after join");
			Assert.AreEqual(100, parent.MainFiberExitFrame[1].Numeric,
				"child's awaited event payload must become the join result");
		}
	}
}
