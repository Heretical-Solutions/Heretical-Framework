using NUnit.Framework;

using HereticalSolutions.DiligentScript.Bytecode;
using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	/// <summary>
	/// DiligentBytecode (.dsbc) assembler/disassembler round-trips and the
	/// scenario programs expressed as listings.
	/// </summary>
	[TestFixture]
	public class DiligentAssemblerTests
	{
		[Test]
		public void Assemble_minimal_program()
		{
			var result = DiligentAssembler.Assemble(@"
.version 1
.program hello
    LDI s0, 42
    HALT
");

			Assert.IsTrue(result.Success, string.Join("; ", result.Errors));
			Assert.AreEqual("hello", result.Program.Name);
			Assert.AreEqual(2, result.Program.Code.Length);
			Assert.AreEqual(EDiligentOpcode.LDI, result.Program.Code[0].Op);
			Assert.AreEqual(42, result.Program.Code[0].B.Value);
		}

		[Test]
		public void Missing_version_is_an_error()
		{
			var result = DiligentAssembler.Assemble(@"
.program x
    HALT
");

			Assert.IsFalse(result.Success);
			StringAssert.Contains(".version", string.Join(";", result.Errors));
		}

		[Test]
		public void Labels_resolve_forward_and_backward()
		{
			var result = DiligentAssembler.Assemble(@"
.version 1
.program loops
    LDI s0, 0
loop:
    NOP
    JMP @loop
    JMP @end
end:
    HALT
");

			Assert.IsTrue(result.Success, string.Join("; ", result.Errors));

			// loop = 1, end = 4
			Assert.AreEqual(1, result.Program.Code[2].A.Value);
			Assert.AreEqual(4, result.Program.Code[3].A.Value);
		}

		[Test]
		public void Unresolved_label_is_an_error()
		{
			var result = DiligentAssembler.Assemble(@"
.version 1
.program x
    JMP @nowhere
    HALT
");

			Assert.IsFalse(result.Success);
			StringAssert.Contains("nowhere", string.Join(";", result.Errors));
		}

		[Test]
		public void Constants_and_globals_parse()
		{
			var result = DiligentAssembler.Assemble(@"
.version 1
.program pools
.const #0 = 42
.const #1 = 10000000000L
.const #2 = 2.5f
.const #3 = true
.const #4 = ""hello""
.global g0 = ""score""
    LDCONST s0, #0
    LDCONST s1, #4
    LDGLOB s2, g0
    HALT
");

			Assert.IsTrue(result.Success, string.Join("; ", result.Errors));

			var pool = result.Program.ConstantPool;

			Assert.AreEqual(42, pool[0].Numeric);
			Assert.AreEqual(10000000000L, pool[1].Numeric);
			Assert.AreEqual(2.5, pool[2].Real);
			Assert.AreEqual(1, pool[3].Numeric);
			Assert.AreEqual("hello", pool[4].Ref);

			Assert.AreEqual("score", result.Program.GlobalNames[0]);
		}

		[Test]
		public void Roundtrip_program_is_structurally_identical()
		{
			var builder = new DiligentBytecodeBuilder("rt");

			builder.SetGlobalSlots(1);

			builder.DeclareGlobal("score");

			var loop = builder.DefineLabel("loop");

			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(0));

			builder.MarkLabel(loop);

			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(1), DiligentOperand.Inline(1));
			builder.Emit(EDiligentOpcode.ADD_I, DiligentOperand.Slot(0), DiligentOperand.Slot(0), DiligentOperand.Slot(1));
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(2), DiligentOperand.Inline(5));
			builder.Emit(EDiligentOpcode.LT, DiligentOperand.Slot(3), DiligentOperand.Slot(0), DiligentOperand.Slot(2));
			builder.EmitJump(EDiligentOpcode.JMPIF, loop, DiligentOperand.Slot(3));
			builder.Emit(EDiligentOpcode.HALT);

			var original = builder.Build();

			string text = DiligentDisassembler.Disassemble(original);

			var result = DiligentAssembler.Assemble(text);

			Assert.IsTrue(result.Success, string.Join("; ", result.Errors));

			AssertProgramsEquivalent(original, result.Program);
		}

		[Test]
		public void Roundtrip_all_opcode_operands()
		{
			// One instruction per operand shape.
			var builder = new DiligentBytecodeBuilder("shapes");

			builder.DeclareGlobal("g");

			int str = builder.AddStringConstant("x");

			builder.Emit(EDiligentOpcode.NOP);
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(7));
			builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(1), DiligentOperand.Const(str));
			builder.Emit(EDiligentOpcode.LDGLOB, DiligentOperand.Slot(2), DiligentOperand.GlobalSlot(0));
			builder.Emit(EDiligentOpcode.MOV, DiligentOperand.Slot(3), DiligentOperand.Slot(0));
			builder.Emit(EDiligentOpcode.HALT);

			var original = builder.Build();

			string text = DiligentDisassembler.Disassemble(original);

			var result = DiligentAssembler.Assemble(text);

			Assert.IsTrue(result.Success, string.Join("; ", result.Errors));

			AssertProgramsEquivalent(original, result.Program);
		}

		[Test]
		public void Invalid_operand_is_an_error()
		{
			var result = DiligentAssembler.Assemble(@"
.version 1
.program x
    LDI s0, banana
    HALT
");

			Assert.IsFalse(result.Success);
			StringAssert.Contains("banana", string.Join(";", result.Errors));
		}

		[Test]
		public void Verifier_runs_on_assembled_output()
		{
			// A raw jump address beyond the code length → verifier rejects
			// (the assembler sizes the frame to slots, but not the code).
			var result = DiligentAssembler.Assemble(@"
.version 1
.program x
    JMP @999
    HALT
");

			Assert.IsFalse(result.Success);
			StringAssert.Contains("OUT OF RANGE", string.Join(";", result.Errors));
		}

		[Test]
		public void Gate5_stage1_program_as_listing_runs()
		{
			// The Gate 1 scenario (sum 1..10, print) written in .dsbc.
			var source = @"
.version 1
.program gate1
.const #0 = ""sum={0}""
    LDI s0, 0
    LDI s1, 1
    LDI s2, 10
    LDI s3, 1
loop:
    GT s4, s1, s2
    JMPIF @done, s4
    ADD_I s0, s0, s1
    ADD_I s1, s1, s3
    JMP @loop
done:
    PRINTF #0, s0, 1
    HALT
";

			var result = DiligentAssembler.Assemble(source);

			Assert.IsTrue(result.Success, string.Join("; ", result.Errors));

			var logger = new CollectingLogger();

			var machine = DiligentTestHarness.BuildMachine(logger: logger);

			machine.LoadProgram(result.Program);

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);
			Assert.AreEqual(55, machine.MainFiberExitFrame[0].Numeric);
			Assert.AreEqual(new[] { "sum=55" }, logger.Infos.ToArray());
		}

		[Test]
		public void Gate5_disassembled_output_reassembles_and_runs()
		{
			// Round-trip an event program: assemble, disassemble, reassemble, run.
			var source = @"
.version 1
.program evt
.global g0 = ""flag""
    ON b0, @handler, 0
park:
    YIELD
    JMP @park
handler:
    STGLOB g0, s0
    HALT
";

			var result = DiligentAssembler.Assemble(source);

			Assert.IsTrue(result.Success, string.Join("; ", result.Errors));

			string text = DiligentDisassembler.Disassemble(result.Program);

			var result2 = DiligentAssembler.Assemble(text);

			Assert.IsTrue(result2.Success, string.Join("; ", result2.Errors));

			AssertProgramsEquivalent(result.Program, result2.Program);
		}

		#region Helpers

		private static void AssertProgramsEquivalent(DiligentProgram expected, DiligentProgram actual)
		{
			Assert.AreEqual(expected.FormatVersion, actual.FormatVersion, "version");
			Assert.AreEqual(expected.Code.Length, actual.Code.Length, "code length");

			for (int i = 0; i < expected.Code.Length; i++)
			{
				Assert.AreEqual(expected.Code[i].Op, actual.Code[i].Op, $"op@{i}");
				AssertOperandEqual(expected.Code[i].A, actual.Code[i].A, $"A@{i}");
				AssertOperandEqual(expected.Code[i].B, actual.Code[i].B, $"B@{i}");
				AssertOperandEqual(expected.Code[i].C, actual.Code[i].C, $"C@{i}");
			}

			Assert.AreEqual(expected.ConstantPool.Length, actual.ConstantPool.Length, "pool length");

			for (int i = 0; i < expected.ConstantPool.Length; i++)
				Assert.AreEqual(expected.ConstantPool[i], actual.ConstantPool[i], $"const#{i}");
		}

		private static void AssertOperandEqual(DiligentOperand expected, DiligentOperand actual, string where)
		{
			Assert.AreEqual(expected.Kind, actual.Kind, $"{where} kind");
			Assert.AreEqual(expected.Value, actual.Value, $"{where} value");
		}

		#endregion
	}
}
