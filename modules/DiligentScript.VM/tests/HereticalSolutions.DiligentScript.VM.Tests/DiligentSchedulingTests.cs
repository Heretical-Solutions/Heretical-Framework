using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	/// <summary>
	/// Multi-fiber scheduling, timer resumptions, budget exhaustion, and the
	/// sync/async execution policy.
	/// </summary>
	[TestFixture]
	public class DiligentSchedulingTests
	{
		#region Helpers

		private static DiligentStackMachine BuildMachineWithClock(
			out DiligentManualClock clock,
			CollectingLogger logger = null)
		{
			clock = new DiligentManualClock();

			return DiligentTestHarness.BuildMachine(logger: logger, clock: clock);
		}

		#endregion

		[Test]
		public void Gate2_two_fibers_round_robin_deterministic()
		{
			// Both fibers: RECORD their id 3 times with YIELD between steps.
			// With budget 1, the round-robin must alternate strictly 0,1,0,1,0,1.
			var executionTrace = new List<int>();

			var table = new DiligentOpcodeTable();

			DiligentDefaultOpcodes.Register(table);

			table.RegisterCustom(0x8002, (ref DiligentInstruction i, DiligentExecutionContext ctx) =>
			{
				executionTrace.Add(ctx.Fiber.Id);

				ctx.Fiber.PC++;

				return EDiligentHandlerResult.Advance;
			});

			table.Freeze();

			var machine = new DiligentStackMachine(table);

			// fiber0 at 0: LDI s0,0 · RECORD · YIELD · s0++ · if s0<3 goto RECORD · HALT
			// fiber1 at 8: same shape.
			var program = new DiligentProgram(
				"roundrobin", 1,
				new DiligentInstruction[]
				{
					DiligentInstruction.Make(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(0)), // 0
					DiligentInstruction.Make((EDiligentOpcode)0x8002),                                                  // 1 RECORD
					DiligentInstruction.Make(EDiligentOpcode.YIELD),                                                    // 2
					DiligentInstruction.Make(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(1)),  // 3
					DiligentInstruction.Make(EDiligentOpcode.ADD_I, DiligentOperand.Slot(0), DiligentOperand.Slot(0), DiligentOperand.Slot(1)), // 4
					DiligentInstruction.Make(EDiligentOpcode.LDI, DiligentOperand.Slot(2), DiligentOperand.Inline(3)),  // 5
					DiligentInstruction.Make(EDiligentOpcode.LT, DiligentOperand.Slot(3), DiligentOperand.Slot(0), DiligentOperand.Slot(2)),    // 6
					DiligentInstruction.Make(EDiligentOpcode.JMPIF, DiligentOperand.Address(1), DiligentOperand.Slot(3)), // 7
					DiligentInstruction.Make(EDiligentOpcode.HALT),                                                     // 8

					DiligentInstruction.Make(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(0)), // 9
					DiligentInstruction.Make((EDiligentOpcode)0x8002),                                                  // 10 RECORD
					DiligentInstruction.Make(EDiligentOpcode.YIELD),                                                    // 11
					DiligentInstruction.Make(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(1)),  // 12
					DiligentInstruction.Make(EDiligentOpcode.ADD_I, DiligentOperand.Slot(0), DiligentOperand.Slot(0), DiligentOperand.Slot(1)), // 13
					DiligentInstruction.Make(EDiligentOpcode.LDI, DiligentOperand.Slot(2), DiligentOperand.Inline(3)),  // 14
					DiligentInstruction.Make(EDiligentOpcode.LT, DiligentOperand.Slot(3), DiligentOperand.Slot(0), DiligentOperand.Slot(2)),    // 15
					DiligentInstruction.Make(EDiligentOpcode.JMPIF, DiligentOperand.Address(10), DiligentOperand.Slot(3)), // 16
					DiligentInstruction.Make(EDiligentOpcode.HALT),                                                     // 17
				},
				new DiligentValue[0], new string[0],
				4, 0,
				DiligentDebugMap.Empty, DiligentProgramMetadata.Empty);

			machine.LoadProgram(program);

			machine.SpawnFiber(9);

			int guard = 1000;

			while (machine.Status == EDiligentExecutionStatus.Running && guard-- > 0)
				machine.Tick(1);

			Assert.Less(guard, 1000, "machine never finished");
			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);

			CollectionAssert.AreEqual(
				new[] { 0, 1, 0, 1, 0, 1 },
				executionTrace,
				"round-robin must alternate fibers deterministically");
		}

		[Test]
		public void Wait_suspends_until_clock_deadline()
		{
			var machine = BuildMachineWithClock(out var clock);

			DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1000));
				b.Emit(EDiligentOpcode.WAIT, DiligentOperand.Slot(0));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(42));
				b.Emit(EDiligentOpcode.HALT);
			});

			machine.Tick(100);

			Assert.AreEqual(EDiligentFiberState.SuspendedTimer, machine.MainFiber.State);
			Assert.AreEqual(EDiligentExecutionStatus.Running, machine.Status);

			clock.Advance(500);

			machine.Tick(100);

			Assert.AreEqual(EDiligentFiberState.SuspendedTimer, machine.MainFiber.State,
				"timer fired early");

			clock.Advance(600); // 1100 >= deadline

			machine.Tick(100);

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
			Assert.AreEqual(42, machine.MainFiberExitFrame[1].Numeric);
		}

		[Test]
		public void Wait_zero_is_a_yield()
		{
			var machine = BuildMachineWithClock(out _);

			DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(0));
				b.Emit(EDiligentOpcode.WAIT, DiligentOperand.Slot(0));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(7));
				b.Emit(EDiligentOpcode.HALT);
			});

			machine.Tick(2); // LDI + WAIT(yield)

			Assert.AreEqual(EDiligentFiberState.Running, machine.MainFiber.State);
			Assert.AreEqual(EDiligentValueKind.Null, machine.MainFiber.CurrentSlots[1].Kind);

			machine.Tick(10);

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
			Assert.AreEqual(7, machine.MainFiberExitFrame[1].Numeric);
		}

		[Test]
		public void Run_throws_when_all_fibers_suspended()
		{
			var machine = BuildMachineWithClock(out _);

			DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(100000));
				b.Emit(EDiligentOpcode.WAIT, DiligentOperand.Slot(0));
				b.Emit(EDiligentOpcode.HALT);
			});

			Assert.Throws<DiligentSuspensionException>(() => machine.Run());
		}

		[Test]
		public async Task RunAsync_completes_timer_wait()
		{
			var machine = DiligentTestHarness.BuildMachine(); // system clock

			DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(20));
				b.Emit(EDiligentOpcode.WAIT, DiligentOperand.Slot(0));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(5));
				b.Emit(EDiligentOpcode.HALT);
			});

			var runTask = machine.RunAsync();

			var completed = await Task.WhenAny(runTask, Task.Delay(5000)) == runTask;

			Assert.IsTrue(completed, "RunAsync hung");
			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
			Assert.AreEqual(5, machine.MainFiberExitFrame[1].Numeric);
		}

		[Test]
		public void Spawned_fiber_receives_args_and_runs()
		{
			var machine = BuildMachineWithClock(out _);

			// main at 0: HALT. spawn target at 2: s0 += 1; HALT
			var program = new DiligentProgram(
				"spawn", 1,
				new[]
				{
					DiligentInstruction.Make(EDiligentOpcode.HALT),                              // 0 main
					DiligentInstruction.Make(EDiligentOpcode.NOP),                               // 1
					DiligentInstruction.Make(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(1)), // 2
					DiligentInstruction.Make(EDiligentOpcode.ADD_I, DiligentOperand.Slot(0), DiligentOperand.Slot(0), DiligentOperand.Slot(1)), // 3
					DiligentInstruction.Make(EDiligentOpcode.HALT),                              // 4
				},
				new DiligentValue[0], new string[0], 2, 0,
				DiligentDebugMap.Empty, DiligentProgramMetadata.Empty);

			machine.LoadProgram(program);

			var fiber = machine.SpawnFiber(2, DiligentValue.FromInt(41));

			// Spawned fibers are swept when dead — capture the result while the
			// fiber is still alive: stop when it's about to HALT (address 4)
			// with the computed value in slot 0.
			int guard = 100;

			while (machine.Status == EDiligentExecutionStatus.Running && guard-- > 0)
			{
				if (fiber.State != EDiligentFiberState.Dead && fiber.PC == 4)
					break;

				machine.Tick(1);
			}

			Assert.AreEqual(EDiligentFiberState.Running, fiber.State,
				"fiber should still be alive at its HALT instruction");
			Assert.AreEqual(42, fiber.CurrentSlots[0].Numeric,
				"spawned fiber must receive and use its argument");
		}

		[Test]
		public void Budget_exhaustion_stops_mid_program_and_resumes()
		{
			var machine = BuildMachineWithClock(out _);

			DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(2));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(2), DiligentOperand.Inline(3));
				b.Emit(EDiligentOpcode.ADD_I, DiligentOperand.Slot(3), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
				b.Emit(EDiligentOpcode.HALT);
			});

			Assert.AreEqual(3, machine.Tick(3));

			Assert.AreEqual(EDiligentExecutionStatus.Running, machine.Status);
			Assert.AreEqual(EDiligentValueKind.Null, machine.MainFiber.CurrentSlots[3].Kind);

			machine.Tick(10);

			Assert.AreEqual(3, machine.MainFiberExitFrame[3].Numeric);
			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
		}

		[Test]
		public void Pause_and_resume_work_at_suspension_point()
		{
			var machine = BuildMachineWithClock(out var clock);

			DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(100));
				b.Emit(EDiligentOpcode.WAIT, DiligentOperand.Slot(0));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(9));
				b.Emit(EDiligentOpcode.HALT);
			});

			machine.Tick(10); // reach WAIT → suspended

			machine.Pause();

			clock.Advance(1000);

			Assert.AreEqual(0, machine.Tick(100), "paused machine must not tick");
			Assert.AreEqual(EDiligentFiberState.SuspendedTimer, machine.MainFiber.State);

			machine.Resume();

			machine.Tick(100);

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
			Assert.AreEqual(9, machine.MainFiberExitFrame[1].Numeric);
		}

		[Test]
		public void UpdateScheduler_pumps_all_attached_machines()
		{
			var scheduler = new DiligentUpdateScheduler { DefaultBudget = 100 };

			var m1 = DiligentTestHarness.BuildMachine();
			var m2 = DiligentTestHarness.BuildMachine();

			foreach (var m in new[] { m1, m2 })
			{
				DiligentTestHarness.BuildAndLoad(m, b =>
				{
					b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1));
					b.Emit(EDiligentOpcode.HALT);
				});

				scheduler.Attach(m);
			}

			Assert.AreEqual(4, scheduler.Tick(), // LDI + HALT per machine
				"one tick should drive every attached machine to completion");

			Assert.AreEqual(EDiligentExecutionStatus.Finished, m1.Status);
			Assert.AreEqual(EDiligentExecutionStatus.Finished, m2.Status);
		}

		[Test]
		public void ImmediateScheduler_runs_machines_to_completion()
		{
			var scheduler = new DiligentImmediateScheduler();

			var machine = DiligentTestHarness.BuildMachine();

			DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				b.Emit(EDiligentOpcode.NOP);
				b.Emit(EDiligentOpcode.HALT);
			});

			scheduler.Attach(machine);

			scheduler.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
		}
	}
}
