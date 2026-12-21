using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	/// <summary>
	/// Performance benchmarks and fault-injection coverage. Benchmark
	/// assertions are conservative performance floors.
	/// </summary>
	[TestFixture]
	public class DiligentBenchmarkAndFaultTests
	{
		private static DiligentProgram BuildArithmeticLoop(long iterations)
		{
			// i=0; loop: i++; if i<N goto loop  (4 instructions per iteration)
			var builder = new DiligentBytecodeBuilder("bench");

			var loop = builder.DefineLabel("loop");

			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(0));
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(1));

			builder.MarkLabel(loop);

			builder.Emit(EDiligentOpcode.ADD_I, DiligentOperand.Slot(0), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
			builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(2),
				DiligentOperand.Const(builder.AddConstant(DiligentValue.FromLong(iterations))));
			builder.Emit(EDiligentOpcode.LT, DiligentOperand.Slot(3), DiligentOperand.Slot(0), DiligentOperand.Slot(2));
			builder.EmitJump(EDiligentOpcode.JMPIF, loop, DiligentOperand.Slot(3));
			builder.Emit(EDiligentOpcode.HALT);

			return builder.Build();
		}

		[Test]
		[Timeout(30000)]
		public void Benchmark_arithmetic_throughput()
		{
			// Editor-safe size: 2M instr in Mono is a long editor freeze;
			// 200k iterations (~800k instructions) measures throughput and
			// completes in well under a second even on slow runtimes.
			const long iterations = 200_000;

			var machine = DiligentTestHarness.BuildMachine();

			machine.LoadProgram(BuildArithmeticLoop(iterations));

			// warm-up
			machine.Run();

			machine.LoadProgramTrusted(BuildArithmeticLoop(iterations));

			var stopwatch = Stopwatch.StartNew();

			machine.Run();

			stopwatch.Stop();

			double instructionsPerSecond =
				machine.TotalInstructionsExecuted / stopwatch.Elapsed.TotalSeconds;

			TestContext.Out.WriteLine(
				$"THROUGHPUT: {machine.TotalInstructionsExecuted} instr in {stopwatch.ElapsedMilliseconds} ms " +
				$"= {instructionsPerSecond:N0} instr/s");

			Assert.AreEqual(iterations, machine.MainFiberExitFrame[0].Numeric);

			Assert.Greater(instructionsPerSecond, 200_000,
				"throughput below the editor floor (targets: 3M editor / 15M standalone)");
		}

		[Test]
		[Timeout(30000)]
		public void Benchmark_event_latency_is_one_tick()
		{
			var binder = new DiligentHostBinder();

			int evt = binder.BindEvent("E", 0);

			// Build the machine WITH the event binding so ON actually registers.
			var machine = new DiligentStackMachine(
				DiligentTestHarness.BuildDefaultTable(),
				bindings: binder.BuildTable());

			var builder = new DiligentBytecodeBuilder("latency");

			builder.DeclareGlobal("fired");

			// handler writes 1 to g0 when the event fires
			builder.Emit(EDiligentOpcode.ON, DiligentOperand.Binding(evt), DiligentOperand.Address(3), DiligentOperand.Inline(0));
			builder.Emit(EDiligentOpcode.YIELD);
			builder.Emit(EDiligentOpcode.JMP, DiligentOperand.Address(1));
			// @3 handler:
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1));
			builder.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(0), DiligentOperand.Slot(0));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			machine.Tick(10); // register ON, park

			Assert.AreEqual(0, machine.Globals[0].Numeric);

			binder.GetEvent(evt).Raise(DiligentEventPayload.Empty);

			// Latency: the handler must run within the very next tick.
			machine.Tick(50);

			Assert.AreEqual(1, machine.Globals[0].Numeric,
				"event handler must fire within one tick of the raise");
		}

		[Test]
		[Timeout(30000)]
		public void Benchmark_1000_idle_suspended_fibers_tick_cost()
		{
			var binder = new DiligentHostBinder();

			int evt = binder.BindEvent("E", 0);

			// Build the machine WITH the event binding so AWAITEVT resolves.
			var machine = new DiligentStackMachine(
				DiligentTestHarness.BuildDefaultTable(),
				bindings: binder.BuildTable());

			var builder = new DiligentBytecodeBuilder("idle");

			builder.Emit(EDiligentOpcode.AWAITEVT, DiligentOperand.Slot(0), DiligentOperand.Binding(evt));
			builder.Emit(EDiligentOpcode.HALT);

			var program = builder.Build();

			machine.LoadProgram(program);

			for (int i = 0; i < 1000; i++)
				machine.SpawnFiber(0);

			// drive all 1000 into suspension
			machine.Tick(2000);

			var stopwatch = Stopwatch.StartNew();

			const int ticks = 100;

			for (int i = 0; i < ticks; i++)
				machine.Tick(1000);

			stopwatch.Stop();

			double msPerTick = stopwatch.Elapsed.TotalMilliseconds / ticks;

			TestContext.Out.WriteLine(
				$"IDLE FIBERS: 1000 suspended × {ticks} ticks = {msPerTick:F3} ms/tick");

			Assert.Less(msPerTick, 100,
				$"idle-fiber tick cost {msPerTick:F3} ms exceeds floor (target < 1 ms)");
		}

		#region Fault injection

		[Test]
		[Timeout(30000)]
		public void Conv_overflow_faults_process()
		{
			var machine = DiligentTestHarness.BuildMachine();

			var builder = new DiligentBytecodeBuilder("overflow");

			builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(0),
				DiligentOperand.Const(builder.AddConstant(DiligentValue.FromFloat(2.5))));
			builder.Emit(EDiligentOpcode.CONV, DiligentOperand.Slot(1), DiligentOperand.Slot(0),
				DiligentOperand.Const(builder.AddStringConstant("int")));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			DiligentRuntimeFaultException fault = null;

			machine.OnFault += f => fault = f;

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Faulted, machine.Status);
			StringAssert.Contains("CANNOT CONVERT", fault.Message);
		}

		[Test]
		[Timeout(30000)]
		public void Fault_message_carries_source_location()
		{
			var machine = DiligentTestHarness.BuildMachine();

			var builder = new DiligentBytecodeBuilder("located");

			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1));
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(0));

			builder.WithSource("quest.ds", 12, 5); // one-shot: maps the IDIV

			builder.Emit(EDiligentOpcode.IDIV, DiligentOperand.Slot(2), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			DiligentRuntimeFaultException fault = null;

			machine.OnFault += f => fault = f;

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Faulted, machine.Status);
			StringAssert.Contains("quest.ds:12:5", fault.Message);
		}

		[Test]
		[Timeout(30000)]
		public void Child_fault_completes_parent_join()
		{
			var host = new DiligentHost(DiligentTestHarness.BuildDefaultTable());

			// child faults immediately
			var childBuilder = new DiligentBytecodeBuilder("child");

			childBuilder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1));
			childBuilder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(0));
			childBuilder.Emit(EDiligentOpcode.IDIV, DiligentOperand.Slot(2), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
			childBuilder.Emit(EDiligentOpcode.HALT);

			host.RegisterProgram("child", childBuilder.Build());

			// parent spawns + joins (must resume even when the child faults)
			var parentBuilder = new DiligentBytecodeBuilder("parent");

			int nameConst = parentBuilder.AddStringConstant("child");

			parentBuilder.Emit(EDiligentOpcode.SPAWN, DiligentOperand.Slot(0), DiligentOperand.Const(nameConst));
			parentBuilder.Emit(EDiligentOpcode.PSTART, DiligentOperand.Slot(0));
			parentBuilder.Emit(EDiligentOpcode.PJOIN, DiligentOperand.Slot(1), DiligentOperand.Slot(0));
			parentBuilder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(2), DiligentOperand.Inline(7));
			parentBuilder.Emit(EDiligentOpcode.HALT);

			var parent = host.CreateProcess();

			parent.LoadProgram(parentBuilder.Build());

			int guard = 100;

			while (parent.Status == EDiligentExecutionStatus.Running && guard-- > 0)
				host.Tick(50);

			Assert.AreEqual(EDiligentExecutionStatus.Finished, parent.Status,
				"parent must resume its join when the child faults");
			Assert.AreEqual(7, parent.MainFiberExitFrame[2].Numeric);
		}

		[Test]
		[Timeout(30000)]
		public void Event_handler_fault_faults_process_with_location()
		{
			var binder = new DiligentHostBinder();

			int evt = binder.BindEvent("E", 0);

			var builder = new DiligentBytecodeBuilder("handlerfault");

			builder.Emit(EDiligentOpcode.ON, DiligentOperand.Binding(evt), DiligentOperand.Address(4), DiligentOperand.Inline(0));
			builder.Emit(EDiligentOpcode.YIELD);
			builder.Emit(EDiligentOpcode.JMP, DiligentOperand.Address(1));
			builder.Emit(EDiligentOpcode.NOP);
			// @4 handler faults:
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1));
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(0));
			builder.WithSource("handler.ds", 9, 3);
			builder.Emit(EDiligentOpcode.IDIV, DiligentOperand.Slot(2), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
			builder.Emit(EDiligentOpcode.HALT);

			var machine = new DiligentStackMachine(
				DiligentTestHarness.BuildDefaultTable(),
				bindings: binder.BuildTable());

			machine.LoadProgram(builder.Build());

			DiligentRuntimeFaultException fault = null;

			machine.OnFault += f => fault = f;

			machine.Tick(10); // register ON

			binder.GetEvent(evt).Raise(DiligentEventPayload.Empty);

			machine.Tick(50); // spawn + run handler → fault

			Assert.AreEqual(EDiligentExecutionStatus.Faulted, machine.Status);
			StringAssert.Contains("handler.ds:9:3", fault.Message);
		}

		[Test]
		[Timeout(30000)]
		public void RunAsync_cancellation_stops_the_process()
		{
			var machine = DiligentTestHarness.BuildMachine();

			var builder = new DiligentBytecodeBuilder("inf");

			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(100000));
			builder.Emit(EDiligentOpcode.WAIT, DiligentOperand.Slot(0));
			builder.Emit(EDiligentOpcode.HALT);

			machine.LoadProgram(builder.Build());

			var cancellation = new HereticalSolutions.Asynchronous.AsyncExecutionContext
			{
				CancellationToken = new CancellationTokenSource(100).Token
			};

			// Drive RunAsync directly (no NUnit async-lambda await): NUnit's
			// ThrowsAsync blocks the main thread while the lambda's continuation
			// posts back to Unity's synchronization context — a guaranteed
			// deadlock on the editor main thread. Instead await the task's
			// completion on a worker and inspect the outcome.
			OperationCanceledException observed = null;

			var runTask = Task.Run(async () =>
			{
				try
				{
					await machine.RunAsync(cancellation).ConfigureAwait(false);
				}
				catch (OperationCanceledException exception)
				{
					observed = exception;
				}
			});

			bool completed = Task.WaitAll(new[] { runTask }, 5000);

			Assert.IsTrue(completed, "RunAsync did not stop after cancellation");
			Assert.IsNotNull(observed, "RunAsync did not throw OperationCanceledException");
		}

		#endregion
	}
}
