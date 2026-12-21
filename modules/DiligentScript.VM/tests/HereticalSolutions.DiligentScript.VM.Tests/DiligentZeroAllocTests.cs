using System;

using NUnit.Framework;

using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	/// <summary>
	/// Zero-alloc sanity: the steady-state
	/// interpreter loop must not allocate. Excluded by design: program load,
	/// fiber spawn (first frames), string ops, PRINT.
	/// </summary>
	[TestFixture]
	public class DiligentZeroAllocTests
	{
		[Test]
		public void Arithmetic_loop_allocates_nothing_steady_state()
		{
			var machine = DiligentTestHarness.BuildMachine();

			// i = 0; loop: i++; if i < N goto loop
			var loopProgram = DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				var loop = b.DefineLabel("loop");

				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(0));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(1));

				b.MarkLabel(loop);

				b.Emit(EDiligentOpcode.ADD_I, DiligentOperand.Slot(0), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(2), DiligentOperand.Inline(10000));
				b.Emit(EDiligentOpcode.LT, DiligentOperand.Slot(3), DiligentOperand.Slot(0), DiligentOperand.Slot(2));
				b.EmitJump(EDiligentOpcode.JMPIF, loop, DiligentOperand.Slot(3));
				b.Emit(EDiligentOpcode.HALT);
			});

			// Warm-up run (first frames rent pooled arrays).
			machine.Run();
			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);

			// Reload identical program state and re-run while measuring.
			machine.LoadProgramTrusted(loopProgram);

			long before = GC.GetAllocatedBytesForCurrentThread();

			machine.Run();

			long delta = GC.GetAllocatedBytesForCurrentThread() - before;

			Assert.AreEqual(10000, machine.MainFiberExitFrame[0].Numeric);

			Assert.AreEqual(0, delta,
				$"Steady-state loop allocated {delta} bytes — violates the zero-alloc rule");
		}
	}
}
