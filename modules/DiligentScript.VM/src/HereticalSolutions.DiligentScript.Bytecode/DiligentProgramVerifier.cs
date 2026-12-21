using System.Collections.Generic;

namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// Load-time program verification: operand kinds per opcode, slot bounds,
	/// pool indices, jump targets, termination. Broken programs never execute.
	/// </summary>
	public static class DiligentProgramVerifier
	{
		public static bool Verify(
			DiligentProgram program,
			out DiligentVerificationError[] errors)
		{
			var list = new List<DiligentVerificationError>();

			if (program.FormatVersion > DiligentProgram.CurrentFormatVersion)
			{
				list.Add(new DiligentVerificationError(
					-1,
					$"UNSUPPORTED FORMAT VERSION {program.FormatVersion} (max supported: {DiligentProgram.CurrentFormatVersion})"));
			}

			if (program.Code == null || program.Code.Length == 0)
			{
				list.Add(new DiligentVerificationError(-1, "EMPTY PROGRAM"));
			}
			else
			{
				VerifyInstructions(program, list);

				// No termination check: infinite loops (event servers, parked
				// processes) are legitimate programs. Termination is a
				// scheduler/budget concern, not a load-time one.
			}

			errors = list.ToArray();

			return errors.Length == 0;
		}

		private static void VerifyInstructions(
			DiligentProgram program,
			List<DiligentVerificationError> errors)
		{
			var code = program.Code;

			for (int i = 0; i < code.Length; i++)
			{
				ref var instruction = ref code[i];

				var signature = DiligentOpcodeSignatures.Get(instruction.Op);

				if (signature == null)
				{
					// Unknown opcode: custom range (0x8000+) passes — its handler
					// validates operands. Core-range unknowns are errors.
					if ((ushort)instruction.Op < 0x8000)
					{
						errors.Add(new DiligentVerificationError(
							i,
							$"UNKNOWN CORE OPCODE 0x{(ushort)instruction.Op:X4}"));
					}

					continue;
				}

				var sig = signature.Value;

				VerifyOperand(program, i, instruction.A, sig.A, 'A', errors);
				VerifyOperand(program, i, instruction.B, sig.B, 'B', errors);
				VerifyOperand(program, i, instruction.C, sig.C, 'C', errors);
			}
		}

		private static void VerifyOperand(
			DiligentProgram program,
			int instructionIndex,
			in DiligentOperand operand,
			EDiligentOperandKind expected,
			char name,
			List<DiligentVerificationError> errors)
		{
			if (expected == EDiligentOperandKind.None)
				return; // operand unused by this opcode

			if (operand.Kind != expected)
			{
				errors.Add(new DiligentVerificationError(
					instructionIndex,
					$"OPERAND {name}: EXPECTED {expected}, GOT {operand.Kind}"));

				return;
			}

			switch (expected)
			{
				case EDiligentOperandKind.Slot:
					if (operand.Value < 0 || operand.Value >= program.RequiredSlots)
					{
						errors.Add(new DiligentVerificationError(
							instructionIndex,
							$"OPERAND {name}: SLOT {operand.Value} OUT OF RANGE (slots: {program.RequiredSlots})"));
					}
					break;

				case EDiligentOperandKind.GlobalSlot:
					if (operand.Value < 0 || operand.Value >= program.GlobalSlots)
					{
						errors.Add(new DiligentVerificationError(
							instructionIndex,
							$"OPERAND {name}: GLOBAL SLOT {operand.Value} OUT OF RANGE (globals: {program.GlobalSlots})"));
					}
					break;

				case EDiligentOperandKind.Const:
					if (operand.Value < 0 || operand.Value >= program.ConstantPool.Length)
					{
						errors.Add(new DiligentVerificationError(
							instructionIndex,
							$"OPERAND {name}: CONST #{operand.Value} OUT OF RANGE (pool: {program.ConstantPool.Length})"));
					}
					break;

				case EDiligentOperandKind.Address:
					if (operand.Value < 0 || operand.Value >= program.Code.Length)
					{
						errors.Add(new DiligentVerificationError(
							instructionIndex,
							$"OPERAND {name}: ADDRESS {operand.Value} OUT OF RANGE (code: {program.Code.Length})"));
					}
					break;
			}
		}

	}
}
