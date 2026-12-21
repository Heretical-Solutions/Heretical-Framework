using System;
using System.Globalization;
using System.Text;

namespace HereticalSolutions.DiligentScript.Bytecode
{
	/// <summary>
	/// Program → DiligentBytecode text (.dsbc). The output is a complete,
	/// re-assemblable description: directives, pools, globals, and every
	/// instruction with labels and source-map comments.
	/// </summary>
	public static class DiligentDisassembler
	{
		public static string Disassemble(DiligentProgram program)
		{
			var sb = new StringBuilder(program.Code.Length * 24);

			sb.Append(".version ").Append(program.FormatVersion).Append('\n');
			sb.Append(".program ").Append(program.Name ?? "unnamed").Append('\n');

			WriteConstants(program, sb);
			WriteStrings(program, sb);
			WriteGlobals(program, sb);

			sb.Append('\n');

			WriteCode(program, sb);

			return sb.ToString();
		}

		private static void WriteConstants(DiligentProgram program, StringBuilder sb)
		{
			var pool = program.ConstantPool;

			for (int i = 0; i < pool.Length; i++)
			{
				sb.Append(".const #").Append(i).Append(" = ");

				AppendValueLiteral(pool[i], sb);

				sb.Append('\n');
			}
		}

		private static void WriteStrings(DiligentProgram program, StringBuilder sb)
		{
			var table = program.StringTable;

			for (int i = 0; i < table.Length; i++)
			{
				sb.Append(".str $").Append(i).Append(" = ");

				AppendStringLiteral(table[i], sb);

				sb.Append('\n');
			}
		}

		private static void WriteGlobals(DiligentProgram program, StringBuilder sb)
		{
			var names = program.GlobalNames;

			for (int i = 0; i < names.Length; i++)
			{
				if (names[i] == null)
					continue;

				sb.Append(".global g").Append(i).Append(" = ");

				AppendStringLiteral(names[i], sb);

				sb.Append('\n');
			}
		}

		private static void WriteCode(DiligentProgram program, StringBuilder sb)
		{
			var code = program.Code;
			var debug = program.Debug;

			for (int i = 0; i < code.Length; i++)
			{
				sb.Append("    ");

				AppendInstruction(code[i], sb);

				var location = debug?.FormatLocation(i);

				if (location != null)
					sb.Append("    -- ").Append(location);

				sb.Append('\n');
			}
		}

		private static void AppendInstruction(in DiligentInstruction instruction, StringBuilder sb)
		{
			sb.Append(DiligentMnemonics.ToMnemonic(instruction.Op));

			if (instruction.A.Kind != EDiligentOperandKind.None)
			{
				sb.Append(' ');

				AppendOperand(instruction.A, sb);
			}

			if (instruction.B.Kind != EDiligentOperandKind.None)
			{
				sb.Append(", ");

				AppendOperand(instruction.B, sb);
			}

			if (instruction.C.Kind != EDiligentOperandKind.None)
			{
				sb.Append(", ");

				AppendOperand(instruction.C, sb);
			}
		}

		private static void AppendOperand(in DiligentOperand operand, StringBuilder sb)
		{
			switch (operand.Kind)
			{
				case EDiligentOperandKind.Slot: sb.Append('s').Append(operand.Value); break;
				case EDiligentOperandKind.GlobalSlot: sb.Append('g').Append(operand.Value); break;
				case EDiligentOperandKind.Upvalue: sb.Append('u').Append(operand.Value); break;
				case EDiligentOperandKind.Const: sb.Append('#').Append(operand.Value); break;
				case EDiligentOperandKind.Address: sb.Append('@').Append(operand.Value); break;
				case EDiligentOperandKind.BindingId: sb.Append('b').Append(operand.Value); break;
				case EDiligentOperandKind.InlineInt: sb.Append(operand.Value); break;
				default: sb.Append('_'); break;
			}
		}

		private static void AppendValueLiteral(in DiligentValue value, StringBuilder sb)
		{
			switch (value.Kind)
			{
				case EDiligentValueKind.Bool:
					sb.Append(value.Numeric != 0 ? "true" : "false");

					break;

				case EDiligentValueKind.Int:
					sb.Append(value.Numeric.ToString(CultureInfo.InvariantCulture));

					break;

				case EDiligentValueKind.Long:
					sb.Append(value.Numeric.ToString(CultureInfo.InvariantCulture)).Append('L');

					break;

				case EDiligentValueKind.Float:
					sb.Append(value.Real.ToString("R", CultureInfo.InvariantCulture)).Append('f');

					break;

				case EDiligentValueKind.String:
					AppendStringLiteral(value.Ref as string, sb);

					break;

				default:
					sb.Append("null");

					break;
			}
		}

		private static void AppendStringLiteral(string value, StringBuilder sb)
		{
			sb.Append('"');

			foreach (char c in value ?? string.Empty)
			{
				switch (c)
				{
					case '"': sb.Append("\\\""); break;
					case '\\': sb.Append("\\\\"); break;
					case '\n': sb.Append("\\n"); break;
					case '\t': sb.Append("\\t"); break;
					case '\r': sb.Append("\\r"); break;
					default: sb.Append(c); break;
				}
			}

			sb.Append('"');
		}
	}
}
