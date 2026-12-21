using System;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	/// <summary>
	/// Background schedulers, cross-thread stress, debug view, breakpoints,
	/// and the trace ring.
	/// </summary>
	[TestFixture]
	public class DiligentThreadingAndDebugTests
	{
		#region Helpers

		private static DiligentProgram BuildInfiniteYieldProgram()
		{
			var builder = new DiligentBytecodeBuilder("yield");

			builder.Emit(EDiligentOpcode.YIELD);
			builder.Emit(EDiligentOpcode.JMP, DiligentOperand.Address(0));
			builder.Emit(EDiligentOpcode.HALT); // unreachable; keeps verifier happy? no — JMP loops back

			return builder.Build();
		}

		#endregion

		[Test]
		public void DedicatedThreadScheduler_drives_machine_to_completion()
		{
			var machine = DiligentTestHarness.BuildMachine();

			var builder = new DiligentBytecodeBuilder("count");

			builder.DeclareGlobal("n");

			// @0..1: g0 = 0 ; @2: step=1 ; @3..7: g0 += step until g0 == 100
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(0));
			builder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(0), DiligentOperand.Slot(0));
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1));
			builder.Emit(EDiligentOpcode.LDGLOB, DiligentOperand.Slot(1), DiligentOperand.GlobalSlot(0));
			builder.Emit(EDiligentOpcode.ADD_I, DiligentOperand.Slot(1), DiligentOperand.Slot(1), DiligentOperand.Slot(0));
			builder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(0), DiligentOperand.Slot(1));
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(2), DiligentOperand.Inline(100));
			builder.Emit(EDiligentOpcode.LT, DiligentOperand.Slot(3), DiligentOperand.Slot(1), DiligentOperand.Slot(2));
			builder.Emit(EDiligentOpcode.JMPIF, DiligentOperand.Address(3), DiligentOperand.Slot(3));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			using (var scheduler = new DiligentDedicatedThreadScheduler())
			{
				scheduler.Attach(machine);

				Assert.IsTrue(
					SpinWait.SpinUntil(() => machine.Status == EDiligentExecutionStatus.Finished, 5000),
					"machine did not finish on a dedicated thread");
			}

			Assert.AreEqual(100, machine.Globals[0].Numeric);
		}

		[Test]
		public void ThreadPoolScheduler_drives_multiple_machines()
		{
			var host = new DiligentHost(DiligentTestHarness.BuildDefaultTable());

			var machines = new DiligentStackMachine[3];

			for (int m = 0; m < 3; m++)
			{
				machines[m] = host.CreateProcess();

				var builder = new DiligentBytecodeBuilder($"m{m}");

				builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(m + 1));
				builder.Emit(EDiligentOpcode.HALT);

				machines[m].LoadProgram(builder.Build());
			}

			using (var scheduler = new DiligentThreadPoolScheduler(workerCount: 2))
			{
				foreach (var machine in machines)
					scheduler.Attach(machine);

				Assert.IsTrue(
					SpinWait.SpinUntil(
						() => Array.TrueForAll(machines, x => x.Status == EDiligentExecutionStatus.Finished),
						5000),
					"pool scheduler did not finish all machines");
			}

			for (int m = 0; m < 3; m++)
				Assert.AreEqual(m + 1, machines[m].MainFiberExitFrame[0].Numeric);
		}

		[Test]
		public void DedicatedScheduler_machine_can_be_stopped_from_another_thread()
		{
			var machine = DiligentTestHarness.BuildMachine();

			machine.LoadProgram(BuildInfiniteYieldProgram());

			var scheduler = new DiligentDedicatedThreadScheduler();

			scheduler.Attach(machine);

			SpinWait.SpinUntil(() => machine.TotalInstructionsExecuted > 10, 2000);

			machine.Stop();

			scheduler.Dispose();

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
		}

		[Test]
		public void TenThousand_signals_from_many_threads_all_delivered()
		{
			var binder = new DiligentHostBinder();

			int evt = binder.BindEvent("E", 0);

			var host = new DiligentHost(
				DiligentTestHarness.BuildDefaultTable(),
				bindings: binder.BuildTable());

			var machine = host.CreateProcess();

			// handler: g0 = g0 + 1 ; main: park forever
			var builder = new DiligentBytecodeBuilder("sink");

			builder.DeclareGlobal("n");

			// g0 = 0 (uninitialized globals are Null; arithmetic on Null faults)
			// @0 LDI, @1 STGLOB, @2 ON, @3 park-loop, @4 NOP, @5.. handler
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(9), DiligentOperand.Inline(0));        // @0
			builder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(0), DiligentOperand.Slot(9)); // @1
			builder.Emit(EDiligentOpcode.ON, DiligentOperand.Binding(evt), DiligentOperand.Address(5), DiligentOperand.Inline(0)); // @2
			builder.Emit(EDiligentOpcode.YIELD);                                                          // @3 park
			builder.Emit(EDiligentOpcode.JMP, DiligentOperand.Address(3));                                // @4
			// @5 handler:
			builder.Emit(EDiligentOpcode.LDGLOB, DiligentOperand.Slot(0), DiligentOperand.GlobalSlot(0)); // @5
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(1));        // @6
			builder.Emit(EDiligentOpcode.ADD_I, DiligentOperand.Slot(0), DiligentOperand.Slot(0), DiligentOperand.Slot(1)); // @7
			builder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(0), DiligentOperand.Slot(0)); // @8
			builder.Emit(EDiligentOpcode.HALT);                                                           // @9

			machine.LoadProgram(builder.Build());

			// Let the main fiber run LDI+STGLOB+ON (3 instructions) and park
			// BEFORE the storm — signals are delivered to currently-registered
			// handlers (unregistered signals are dropped by design).
			host.Tick(4);

			const int total = 10000;

			var raiseTasks = new Task[4];

			for (int t = 0; t < raiseTasks.Length; t++)
			{
				int threadIndex = t;

				raiseTasks[t] = Task.Run(() =>
				{
					var binding = binder.GetEvent(evt);

					for (int i = 0; i < total / raiseTasks.Length; i++)
						binding.Raise(DiligentEventPayload.Empty);
				});
			}

			Task.WaitAll(raiseTasks);

			int guard = 30000;

			while (machine.Globals[0].Numeric != total && guard-- > 0)
				host.Tick(10000);

			Assert.AreEqual(total, machine.Globals[0].Numeric,
				"every signal must spawn exactly one handler fiber");
		}

		[Test]
		public void DebugView_snapshot_and_slots()
		{
			var machine = DiligentTestHarness.BuildMachine();

			var builder = new DiligentBytecodeBuilder("dbg");

			builder.WithSource("dbg.ds", 1, 1);

			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(42)); // @0

			builder.Emit(EDiligentOpcode.YIELD); // @1
			builder.Emit(EDiligentOpcode.JMP, DiligentOperand.Address(1)); // @2

			machine.LoadProgram(builder.Build());

			machine.Tick(2); // LDI + YIELD → parked

			var view = new DiligentDebugView(machine);

			var fibers = view.Fibers;

			Assert.AreEqual(1, fibers.Length);
			Assert.AreEqual(EDiligentFiberState.Running, fibers[0].State);
			// After LDI+YIELD the fiber parks on the jump-back, PC = the JMP.
			StringAssert.StartsWith("JMP", fibers[0].Instruction);

			var slots = view.GetFiberSlots(0);

			Assert.AreEqual(42, slots[0].Numeric);
		}

		[Test]
		public void Breakpoint_pauses_process_and_reports()
		{
			var machine = DiligentTestHarness.BuildMachine();

			var builder = new DiligentBytecodeBuilder("bp");

			builder.Emit(EDiligentOpcode.NOP); // @0
			builder.Emit(EDiligentOpcode.NOP); // @1
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(7)); // @2
			builder.Emit(EDiligentOpcode.HALT); // @3

			machine.LoadProgram(builder.Build());

			var view = new DiligentDebugView(machine);

			int hitFiber = -1;

			int hitPc = -1;

			view.OnBreakpointHit += (fiberId, pc) => { hitFiber = fiberId; hitPc = pc; };

			view.SetBreakpoint((m, fiberId, pc) => pc == 2);

			machine.Tick(100);

			Assert.AreEqual(EDiligentExecutionStatus.Paused, machine.Status);
			Assert.AreEqual(0, hitFiber);
			Assert.AreEqual(2, hitPc);

			view.ClearBreakpoints();

			machine.Resume();

			machine.Tick(100);

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
		}

		[Test]
		public void TraceRing_records_recent_instructions()
		{
			var machine = DiligentTestHarness.BuildMachine();

			var builder = new DiligentBytecodeBuilder("trace");

			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1));
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(2));
			builder.Emit(EDiligentOpcode.ADD_I, DiligentOperand.Slot(0), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			machine.Run();

			var view = new DiligentDebugView(machine);

			var trace = view.GetTrace(4);

			Assert.AreEqual(4, trace.Length);
			StringAssert.Contains("ADD_I", trace[2]);
			StringAssert.Contains("HALT", trace[3]);
		}

		[Test]
		public void PSET_PGET_are_cross_thread_safe()
		{
			var host = new DiligentHost(DiligentTestHarness.BuildDefaultTable());

			var childBuilder = new DiligentBytecodeBuilder("child");

			childBuilder.DeclareGlobal("v");

			childBuilder.Emit(EDiligentOpcode.YIELD);
			childBuilder.Emit(EDiligentOpcode.JMP, DiligentOperand.Address(0));
			childBuilder.Emit(EDiligentOpcode.HALT);

			host.RegisterProgram("child", childBuilder.Build());

			var parent = host.CreateProcess();

			var child = host.SpawnChild(parent, "child");

			child.Resume(); // start ticking on its dedicated thread

			using (var scheduler = new DiligentDedicatedThreadScheduler())
			{
				scheduler.Attach(child);

				// Hammer PSET/PGET from the parent (main thread) while the
				// child ticks on its own thread — must never tear.
				var parentBuilder = new DiligentBytecodeBuilder("parent");

				int nameConst = parentBuilder.AddStringConstant("v");

				for (int i = 0; i < 50; i++)
				{
					parentBuilder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(i));
					parentBuilder.Emit(EDiligentOpcode.PSET, DiligentOperand.Slot(0), DiligentOperand.Const(nameConst), DiligentOperand.Slot(1));
					parentBuilder.Emit(EDiligentOpcode.PGET, DiligentOperand.Slot(2), DiligentOperand.Slot(0), DiligentOperand.Const(nameConst));
				}

				parentBuilder.Emit(EDiligentOpcode.HALT);

				var parentProgram = parentBuilder.Build();

				// give the parent the child handle in slot 0
				parent.LoadProgram(parentProgram);

				parent.SetEntryArgument(0, DiligentValue.FromHandle(child.Handle));

				Assert.DoesNotThrow(() => parent.Run());
			}

			child.Stop();
		}
	}
}
