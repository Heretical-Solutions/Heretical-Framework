using System;

using NUnit.Framework;

namespace HereticalSolutions.DiligentScript.Tests
{
	[TestFixture]
	public class DiligentBuilderAndVerifierTests
	{
		[Test]
		public void Labels_resolve_to_addresses()
		{
			var builder = new DiligentBytecodeBuilder("labels");

			var loop = builder.DefineLabel("loop");

			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1));

			builder.MarkLabel(loop);

			builder.Emit(EDiligentOpcode.NOP);

			builder.EmitJump(EDiligentOpcode.JMP, loop);

			var program = builder.Build();

			// LDI @0, NOP @1 (label target), JMP @2 → address 1.
			Assert.AreEqual(1, program.Code[2].A.Value);
		}

		[Test]
		public void Constants_dedup()
		{
			var builder = new DiligentBytecodeBuilder("pool");

			int a = builder.AddConstant(DiligentValue.FromInt(5));
			int b = builder.AddConstant(DiligentValue.FromInt(5));
			int c = builder.AddConstant(DiligentValue.FromInt(6));

			Assert.AreEqual(a, b);
			Assert.AreNotEqual(a, c);
			Assert.AreEqual(2, builder.Build().ConstantPool.Length);
		}

		[Test]
		public void Unresolved_label_throws_at_build()
		{
			var builder = new DiligentBytecodeBuilder("broken");

			builder.EmitJump(EDiligentOpcode.JMP, builder.DefineLabel("nowhere"));

			Assert.Throws<InvalidOperationException>(() => builder.Build());
		}

		[Test]
		public void Verifier_accepts_valid_program()
		{
			var builder = new DiligentBytecodeBuilder("valid");

			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1));

			builder.Emit(EDiligentOpcode.HALT);

			Assert.IsTrue(
				DiligentProgramVerifier.Verify(builder.Build(), out var errors),
				string.Join("; ", Array.ConvertAll(errors, e => e.ToString())));
		}

		[Test]
		public void Verifier_rejects_bad_slot()
		{
			var builder = new DiligentBytecodeBuilder("badslot");

			// Slot 10 used but RequiredSlots will only be 11 via tracking —
			// so use an operand the builder can't see: emit LDI to slot 0,
			// then hand-craft an instruction with an out-of-range slot.
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1));

			builder.Emit(EDiligentOpcode.HALT);

			var program = builder.Build();

			var tampered = new DiligentProgram(
				"tampered", 1,
				new[]
				{
					DiligentInstruction.Make(EDiligentOpcode.MOV,
						DiligentOperand.Slot(0),
						DiligentOperand.Slot(999)),
					DiligentInstruction.Make(EDiligentOpcode.HALT)
				},
				program.ConstantPool, program.StringTable,
				1, 0,
				DiligentDebugMap.Empty, DiligentProgramMetadata.Empty);

			Assert.IsFalse(DiligentProgramVerifier.Verify(tampered, out var errors));

			StringAssert.Contains("SLOT 999", string.Join(";", Array.ConvertAll(errors, e => e.ToString())));
		}

		[Test]
		public void Verifier_rejects_bad_jump_target()
		{
			var tampered = new DiligentProgram(
				"tampered", 1,
				new[]
				{
					DiligentInstruction.Make(EDiligentOpcode.JMP, DiligentOperand.Address(50)),
					DiligentInstruction.Make(EDiligentOpcode.HALT)
				},
				new DiligentValue[0], new string[0],
				0, 0,
				DiligentDebugMap.Empty, DiligentProgramMetadata.Empty);

			Assert.IsFalse(DiligentProgramVerifier.Verify(tampered, out var errors));

			StringAssert.Contains("ADDRESS 50", string.Join(";", Array.ConvertAll(errors, e => e.ToString())));
		}

		[Test]
		public void Verifier_accepts_infinite_loop_programs()
		{
			// Event servers and parked processes loop forever — legitimate.
			var loop = new DiligentProgram(
				"loop", 1,
				new[]
				{
					DiligentInstruction.Make(EDiligentOpcode.YIELD),
					DiligentInstruction.Make(EDiligentOpcode.JMP, DiligentOperand.Address(0)),
				},
				new DiligentValue[0], new string[0],
				0, 0,
				DiligentDebugMap.Empty, DiligentProgramMetadata.Empty);

			Assert.IsTrue(DiligentProgramVerifier.Verify(loop, out var errors),
				string.Join(";", Array.ConvertAll(errors, e => e.ToString())));
		}

		[Test]
		public void Verifier_rejects_newer_format_version()
		{
			var tampered = new DiligentProgram(
				"future", (ushort)(DiligentProgram.CurrentFormatVersion + 1),
				new[] { DiligentInstruction.Make(EDiligentOpcode.HALT) },
				new DiligentValue[0], new string[0],
				0, 0,
				DiligentDebugMap.Empty, DiligentProgramMetadata.Empty);

			Assert.IsFalse(DiligentProgramVerifier.Verify(tampered, out var errors));

			StringAssert.Contains("FORMAT VERSION", string.Join(";", Array.ConvertAll(errors, e => e.ToString())));
		}

		[Test]
		public void Builder_rejects_wrong_operand_kind_at_emission()
		{
			var builder = new DiligentBytecodeBuilder("typesafe");

			// JMP expects an Address operand for A — a Slot must throw NOW.
			Assert.Throws<InvalidOperationException>(() =>
				builder.Emit(EDiligentOpcode.JMP, DiligentOperand.Slot(0)));
		}

		[Test]
		public void Debug_map_records_source_lines()
		{
			var builder = new DiligentBytecodeBuilder("mapped");

			builder.WithSource("quest.ds", 10, 4);

			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(0), DiligentOperand.Inline(1));

			builder.Emit(EDiligentOpcode.HALT);

			var program = builder.Build();

			Assert.AreEqual("quest.ds:10:4", program.Debug.FormatLocation(0));

			Assert.IsNull(program.Debug.FormatLocation(1));
		}
	}
}
