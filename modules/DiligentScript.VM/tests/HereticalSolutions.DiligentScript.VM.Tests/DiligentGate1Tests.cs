using NUnit.Framework;

using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	/// <summary>
	/// A hand-built program doing arithmetic in a loop with a print runs
	/// to completion on the sync runner.
	/// </summary>
	[TestFixture]
	public class DiligentGate1Tests
	{
		[Test]
		public void Gate1_arithmetic_loop_print()
		{
			var logger = new CollectingLogger();

			var machine = DiligentTestHarness.BuildMachine(logger: logger);

			// sum = 0
			// for i = 1..10: sum += i
			// print "sum={sum}" → "55"
			var program = DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				var loop = b.DefineLabel("loop");
				var done = b.DefineLabel("done");

				b.WithSource("gate1.ds", 1, 1);

				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(0)); // sum
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(1)); // i
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(2), DiligentOperand.Inline(10)); // limit
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(3), DiligentOperand.Inline(1)); // step

				b.MarkLabel(loop);

				b.WithSource("gate1.ds", 4, 5);

				b.Emit(EDiligentOpcode.GT, DiligentOperand.Slot(4), DiligentOperand.Slot(1), DiligentOperand.Slot(2));
				b.EmitJump(EDiligentOpcode.JMPIF, done, DiligentOperand.Slot(4));

				b.Emit(EDiligentOpcode.ADD_I, DiligentOperand.Slot(0), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
				b.Emit(EDiligentOpcode.ADD_I, DiligentOperand.Slot(1), DiligentOperand.Slot(1), DiligentOperand.Slot(3));
				b.EmitJump(EDiligentOpcode.JMP, loop);

				b.MarkLabel(done);

				b.WithSource("gate1.ds", 8, 1);

				b.Emit(EDiligentOpcode.PRINTF,
					DiligentOperand.Const(b.AddStringConstant("sum={0}")),
					DiligentOperand.Slot(0),
					DiligentOperand.Inline(1));

				b.Emit(EDiligentOpcode.HALT);
			});

			Assert.IsNotNull(program.Debug.FormatLocation(0));

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);

			Assert.AreEqual(55, machine.MainFiberExitFrame[0].Numeric);

			Assert.AreEqual(new[] { "sum=55" }, logger.Infos.ToArray());
		}

		[Test]
		public void Run_throws_on_unresolvable_suspension()
		{
			// A custom "suspend forever" opcode proves the loud-failure rule.
			var table = new DiligentOpcodeTable();

			DiligentDefaultOpcodes.Register(table);

			table.RegisterCustom(0x8001, (ref DiligentInstruction i, DiligentExecutionContext ctx) =>
			{
				ctx.Fiber.State = EDiligentFiberState.SuspendedTimer;

				return EDiligentHandlerResult.Suspend;
			});

			table.Freeze();

			var machine = new DiligentStackMachine(table);

			var program = new DiligentProgram(
				"suspend", 1,
				new[]
				{
					DiligentInstruction.Make((EDiligentOpcode)0x8001),
					DiligentInstruction.Make(EDiligentOpcode.HALT)
				},
				new DiligentValue[0], new string[0], 0, 0,
				DiligentDebugMap.Empty, DiligentProgramMetadata.Empty);

			machine.LoadProgram(program);

			Assert.Throws<DiligentSuspensionException>(() => machine.Run());

			// But a budgeted Tick simply stops and can resume later:
			var machine2 = new DiligentStackMachine(table);

			machine2.LoadProgram(program);

			Assert.AreEqual(1, machine2.Tick(10));

			Assert.AreEqual(EDiligentExecutionStatus.Running, machine2.Status);
		}
	}
}
