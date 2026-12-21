using System;

using NUnit.Framework;

using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	/// <summary>
	/// Per-opcode semantics for the core families, executed through the
	/// real machine against hand-built programs.
	/// </summary>
	[TestFixture]
	public class DiligentOpcodeSemanticsTests
	{
		private DiligentStackMachine machine;

		[SetUp]
		public void Setup()
		{
			machine = DiligentTestHarness.BuildMachine();
		}

		private DiligentValue[] RunAndGetSlots(
			System.Action<DiligentBytecodeBuilder> emit,
			int slotCount)
		{
			DiligentTestHarness.BuildAndLoad(machine, emit);

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);

			// Dead fibers are swept; the machine preserves the main fiber's
			// final frame for exactly this kind of inspection.
			return machine.MainFiberExitFrame;
		}

		[Test]
		public void Arithmetic_typed_int()
		{
			var slots = RunAndGetSlots(b =>
			{
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(2));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(3));
				b.Emit(EDiligentOpcode.ADD_I, DiligentOperand.Slot(2), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
				b.Emit(EDiligentOpcode.MUL_I, DiligentOperand.Slot(3), DiligentOperand.Slot(2), DiligentOperand.Slot(0));
				b.Emit(EDiligentOpcode.SUB_I, DiligentOperand.Slot(4), DiligentOperand.Slot(3), DiligentOperand.Slot(1));
				b.Emit(EDiligentOpcode.HALT);
			}, 5);

			Assert.AreEqual(5, slots[2].Numeric);   // 2+3
			Assert.AreEqual(10, slots[3].Numeric);  // 5*2
			Assert.AreEqual(7, slots[4].Numeric);   // 10-3
		}

		[Test]
		public void Arithmetic_generic_promotes()
		{
			var slots = RunAndGetSlots(b =>
			{
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(2));
				b.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(1),
					DiligentOperand.Const(b.AddConstant(DiligentValue.FromFloat(0.5))));
				b.Emit(EDiligentOpcode.ADD, DiligentOperand.Slot(2), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
				b.Emit(EDiligentOpcode.HALT);
			}, 3);

			Assert.AreEqual(EDiligentValueKind.Float, slots[2].Kind);
			Assert.AreEqual(2.5, slots[2].Real);
		}

		[Test]
		public void Add_generic_concatenates_strings_only_with_strings()
		{
			var slots = RunAndGetSlots(b =>
			{
				int hello = b.AddStringConstant("hello ");
				int world = b.AddStringConstant("world");

				b.Emit(EDiligentOpcode.LDSTR, DiligentOperand.Slot(0), DiligentOperand.Const(hello));
				b.Emit(EDiligentOpcode.LDSTR, DiligentOperand.Slot(1), DiligentOperand.Const(world));
				b.Emit(EDiligentOpcode.ADD, DiligentOperand.Slot(2), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
				b.Emit(EDiligentOpcode.HALT);
			}, 3);

			Assert.AreEqual("hello world", slots[2].Ref);
		}

		[Test]
		public void Integer_division_faults_on_zero()
		{
			DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(5));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(0));
				b.Emit(EDiligentOpcode.IDIV, DiligentOperand.Slot(2), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
				b.Emit(EDiligentOpcode.HALT);
			});

			DiligentRuntimeFaultException fault = null;

			machine.OnFault += f => fault = f;

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Faulted, machine.Status);
			StringAssert.Contains("DIVISION BY ZERO", fault.Message);
		}

		[Test]
		public void Comparison_and_boolean_ops()
		{
			var slots = RunAndGetSlots(b =>
			{
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(2));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(3));

				b.Emit(EDiligentOpcode.LT, DiligentOperand.Slot(2), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
				b.Emit(EDiligentOpcode.GT, DiligentOperand.Slot(3), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
				b.Emit(EDiligentOpcode.NOT, DiligentOperand.Slot(4), DiligentOperand.Slot(3));
				b.Emit(EDiligentOpcode.AND, DiligentOperand.Slot(5), DiligentOperand.Slot(2), DiligentOperand.Slot(4));
				b.Emit(EDiligentOpcode.EQ, DiligentOperand.Slot(6), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
				b.Emit(EDiligentOpcode.HALT);
			}, 7);

			Assert.AreEqual(1, slots[2].Numeric); // 2<3 true
			Assert.AreEqual(0, slots[3].Numeric); // 2>3 false
			Assert.AreEqual(1, slots[4].Numeric); // !false true
			Assert.AreEqual(1, slots[5].Numeric); // true && true
			Assert.AreEqual(0, slots[6].Numeric); // 2==3 false
		}

		[Test]
		public void Jumps_implement_loops()
		{
			// counter=0; loop: counter++; if counter<5 goto loop
			var slots = RunAndGetSlots(b =>
			{
				var loop = b.DefineLabel("loop");

				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(0));

				b.MarkLabel(loop);

				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(1));
				b.Emit(EDiligentOpcode.ADD_I, DiligentOperand.Slot(0), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(2), DiligentOperand.Inline(5));
				b.Emit(EDiligentOpcode.LT, DiligentOperand.Slot(3), DiligentOperand.Slot(0), DiligentOperand.Slot(2));

				b.EmitJump(EDiligentOpcode.JMPIF, loop, DiligentOperand.Slot(3));

				b.Emit(EDiligentOpcode.HALT);
			}, 4);

			Assert.AreEqual(5, slots[0].Numeric);
		}

		[Test]
		public void Scall_passes_args_and_returns_result()
		{
			// main: s0 = 41; s2 = addOne(s0); HALT
			// fn:   s0 = s0 + 1; RET s0   (entry arity 1 → s0 copied into callee)
			var program = new DiligentProgram(
				"scall", 1,
				new[]
				{
					DiligentInstruction.Make(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(41)),
					DiligentInstruction.Make(EDiligentOpcode.SCALL, DiligentOperand.Slot(2), DiligentOperand.Address(3), DiligentOperand.Slot(0)),
					DiligentInstruction.Make(EDiligentOpcode.HALT),
					DiligentInstruction.Make(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(1)),
					DiligentInstruction.Make(EDiligentOpcode.ADD_I, DiligentOperand.Slot(0), DiligentOperand.Slot(0), DiligentOperand.Slot(1)),
					DiligentInstruction.Make(EDiligentOpcode.RET, DiligentOperand.Slot(0)),
				},
				new DiligentValue[0], new string[0],
				3, 0,
				DiligentDebugMap.Empty, DiligentProgramMetadata.Empty,
				entryArity: 1);

			machine.LoadProgram(program);

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
			Assert.AreEqual(42, machine.MainFiberExitFrame[2].Numeric);
		}

		[Test]
		public void List_ops_roundtrip()
		{
			var slots = RunAndGetSlots(b =>
			{
				b.Emit(EDiligentOpcode.LDLIST, DiligentOperand.Slot(0));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(10));
				b.Emit(EDiligentOpcode.LPUSH, DiligentOperand.Slot(0), DiligentOperand.Slot(1));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(20));
				b.Emit(EDiligentOpcode.LPUSH, DiligentOperand.Slot(0), DiligentOperand.Slot(1));
				b.Emit(EDiligentOpcode.LENC, DiligentOperand.Slot(2), DiligentOperand.Slot(0));
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(3), DiligentOperand.Inline(1));
				b.Emit(EDiligentOpcode.LGET, DiligentOperand.Slot(4), DiligentOperand.Slot(0), DiligentOperand.Slot(3));
				b.Emit(EDiligentOpcode.LPOP, DiligentOperand.Slot(5), DiligentOperand.Slot(0));
				b.Emit(EDiligentOpcode.HALT);
			}, 6);

			Assert.AreEqual(2, slots[2].Numeric);  // count after 2 pushes
			Assert.AreEqual(20, slots[4].Numeric); // index 1
			Assert.AreEqual(20, slots[5].Numeric); // popped
		}

		[Test]
		public void Conv_and_tryconv_behave()
		{
			var slots = RunAndGetSlots(b =>
			{
				int toInt = b.AddStringConstant("int");
				int toString = b.AddStringConstant("string");

				b.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(0),
					DiligentOperand.Const(b.AddConstant(DiligentValue.FromFloat(3.0))));
				b.Emit(EDiligentOpcode.CONV, DiligentOperand.Slot(1), DiligentOperand.Slot(0), DiligentOperand.Const(toInt));
				b.Emit(EDiligentOpcode.CONV, DiligentOperand.Slot(2), DiligentOperand.Slot(1), DiligentOperand.Const(toString));

				// failing conversion → TRYCONV gives Null
				b.Emit(EDiligentOpcode.LDSTR, DiligentOperand.Slot(3),
					DiligentOperand.Const(b.AddStringConstant("nope")));
				b.Emit(EDiligentOpcode.TRYCONV, DiligentOperand.Slot(4), DiligentOperand.Slot(3), DiligentOperand.Const(toInt));

				b.Emit(EDiligentOpcode.HALT);
			}, 5);

			Assert.AreEqual(EDiligentValueKind.Int, slots[1].Kind);
			Assert.AreEqual(3, slots[1].Numeric);
			Assert.AreEqual("3", slots[2].Ref);
			Assert.AreEqual(EDiligentValueKind.Null, slots[4].Kind);
		}

		[Test]
		public void Conv_faults_on_invalid_conversion()
		{
			DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				b.Emit(EDiligentOpcode.LDSTR, DiligentOperand.Slot(0),
					DiligentOperand.Const(b.AddStringConstant("not a number")));
				b.Emit(EDiligentOpcode.CONV, DiligentOperand.Slot(1), DiligentOperand.Slot(0),
					DiligentOperand.Const(b.AddStringConstant("int")));
				b.Emit(EDiligentOpcode.HALT);
			});

			DiligentRuntimeFaultException fault = null;

			machine.OnFault += f => fault = f;

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Faulted, machine.Status);
			StringAssert.Contains("CANNOT CONVERT", fault.Message);
		}

		[Test]
		public void Assert_fails_with_message()
		{
			DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				b.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(0),
					DiligentOperand.Const(b.AddConstant(DiligentValue.FromBool(false))));
				b.Emit(EDiligentOpcode.ASSERT, DiligentOperand.Slot(0),
					DiligentOperand.Const(b.AddStringConstant("must be true")));
				b.Emit(EDiligentOpcode.HALT);
			});

			DiligentRuntimeFaultException fault = null;

			machine.OnFault += f => fault = f;

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Faulted, machine.Status);
			StringAssert.Contains("must be true", fault.Message);
		}

		[Test]
		public void Assert_needs_bool_not_truthiness()
		{
			// int 5 in the assert slot must fault — no truthiness coercion.
			DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(5));
				b.Emit(EDiligentOpcode.ASSERT, DiligentOperand.Slot(0),
					DiligentOperand.Const(b.AddStringConstant("x")));
				b.Emit(EDiligentOpcode.HALT);
			});

			machine.OnFault += _ => { };

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Faulted, machine.Status);
		}

		[Test]
		public void Tick_respects_budget()
		{
			DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				b.Emit(EDiligentOpcode.NOP);
				b.Emit(EDiligentOpcode.NOP);
				b.Emit(EDiligentOpcode.NOP);
				b.Emit(EDiligentOpcode.HALT);
			});

			Assert.AreEqual(2, machine.Tick(2));
			Assert.AreEqual(EDiligentExecutionStatus.Running, machine.Status);

			Assert.AreEqual(1, machine.Step());

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
		}

		[Test]
		public void Globals_are_process_scoped()
		{
			DiligentTestHarness.BuildAndLoad(machine, b =>
			{
				b.SetGlobalSlots(2);

				b.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(99));
				b.Emit(EDiligentOpcode.STGLOB, DiligentOperand.GlobalSlot(1), DiligentOperand.Slot(0));
				b.Emit(EDiligentOpcode.LDGLOB, DiligentOperand.Slot(1), DiligentOperand.GlobalSlot(1));
				b.Emit(EDiligentOpcode.HALT);
			});

			machine.Run();

			Assert.AreEqual(99, machine.Globals[1].Numeric);
			Assert.AreEqual(99, machine.MainFiberExitFrame[1].Numeric);
		}

		[Test]
		public void LoadProgram_rejects_invalid_program()
		{
			var invalid = new DiligentProgram(
				"invalid", 1,
				new[]
				{
					DiligentInstruction.Make(EDiligentOpcode.MOV,
						DiligentOperand.Slot(0),
						DiligentOperand.Slot(999)), // out-of-range slot
					DiligentInstruction.Make(EDiligentOpcode.HALT)
				},
				new DiligentValue[0], new string[0], 1, 0,
				DiligentDebugMap.Empty, DiligentProgramMetadata.Empty);

			Assert.Throws<InvalidOperationException>(() => machine.LoadProgram(invalid));
		}

		[Test]
		public void Custom_opcode_registers_and_executes()
		{
			var table = DiligentTestHarness.BuildDefaultTable();

			// table is frozen — build a fresh one for the custom test.
			var customTable = new DiligentOpcodeTable();

			DiligentDefaultOpcodes.Register(customTable);

			bool executed = false;

			customTable.RegisterCustom(0x8000, (ref DiligentInstruction i, DiligentExecutionContext ctx) =>
			{
				executed = true;

				ctx.Fiber.PC++;

				return EDiligentHandlerResult.Advance;
			});

			customTable.Freeze();

			var customMachine = new DiligentStackMachine(customTable);

			var program = new DiligentProgram(
				"custom", 1,
				new[]
				{
					DiligentInstruction.Make((EDiligentOpcode)0x8000),
					DiligentInstruction.Make(EDiligentOpcode.HALT)
				},
				new DiligentValue[0], new string[0], 0, 0,
				DiligentDebugMap.Empty, DiligentProgramMetadata.Empty);

			customMachine.LoadProgram(program);

			customMachine.Run();

			Assert.IsTrue(executed);
			Assert.AreEqual(EDiligentExecutionStatus.Finished, customMachine.Status);
		}
	}
}
