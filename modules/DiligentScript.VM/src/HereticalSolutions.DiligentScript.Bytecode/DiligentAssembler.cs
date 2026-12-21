using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HereticalSolutions.DiligentScript.Bytecode
{
	/// <summary>
	/// DiligentBytecode text (.dsbc) → <see cref="DiligentProgram"/>. Hand-written
	/// line parser over the opcode signature table. Produces a verified program
	/// (labels resolved, pools built, format version checked).
	///
	/// Grammar:
	///   .version &lt;uint&gt;
	///   .program &lt;name&gt;
	///   .const #N = &lt;int|longL|floatf|true|false|"str"&gt;
	///   .str $N = "str"
	///   .global gN = "name"
	///   label:
	///   MNEMONIC [op] [, op] [, op]     [-- comment]
	/// Operands: sN gN uN #N @N bN plain-int; @label for jump targets.
	/// </summary>
	public static class DiligentAssembler
	{
		public sealed class AssembleResult
		{
			public bool Success;

			public DiligentProgram Program;

			public string[] Errors;
		}

		public static AssembleResult Assemble(string source)
		{
			var errors = new List<string>();

			ushort version = DiligentProgram.CurrentFormatVersion;
			string programName = "asm";
			bool versionSeen = false;

			var poolList = new List<DiligentValue>();
			var stringTable = new List<string>();
			var globalNames = new List<string>();

			var builder = new DiligentBytecodeBuilder(programName);

			var labels = new Dictionary<string, int>(StringComparer.Ordinal);

			// pending label references: (codeIndex, operandSlot 0|1|2, labelName, line)
			var patches = new List<(int codeIndex, int operandSlot, string label, int line)>();

			var instructions = new List<DiligentInstruction>();

			string[] lines = source.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);

			int maxSlot = -1;

			int maxGlobal = -1;

			for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
			{
				int lineNo = lineIndex + 1;

				string raw = StripComment(lines[lineIndex]).Trim();

				if (raw.Length == 0)
					continue;

				if (raw.StartsWith("."))
				{
					ParseDirective(
						raw, lineNo, errors,
						ref version, ref versionSeen, ref programName,
						poolList, stringTable, globalNames);

					continue;
				}

				if (raw.EndsWith(":"))
				{
					string label = raw.Substring(0, raw.Length - 1).Trim();

					if (!IsIdentifier(label))
					{
						errors.Add($"{lineNo}: INVALID LABEL '{label}'");
					}
					else if (labels.ContainsKey(label))
					{
						errors.Add($"{lineNo}: DUPLICATE LABEL '{label}'");
					}
					else
					{
						labels[label] = instructions.Count;
					}

					continue;
				}

				var instruction = ParseInstruction(
					raw, lineNo, instructions.Count, patches, errors);

				if (instruction.HasValue)
				{
					TrackMaxSlot(instruction.Value, ref maxSlot);

					TrackMaxGlobal(instruction.Value, ref maxGlobal);

					instructions.Add(instruction.Value);
				}
			}

			ResolvePatches(instructions, patches, labels, errors);

			if (!versionSeen)
				errors.Add("MISSING .version DIRECTIVE");

			if (errors.Count > 0)
			{
				return new AssembleResult { Success = false, Errors = errors.ToArray() };
			}

			// Globals: declared names size the frame, but gN operands can
			// exceed it (unnamed globals) — size to the max used.
			int globalSlots = globalNames.Count;

			if (maxGlobal + 1 > globalSlots)
				globalSlots = maxGlobal + 1;

			var program = new DiligentProgram(
				programName,
				version,
				instructions.ToArray(),
				poolList.ToArray(),
				stringTable.ToArray(),
				requiredSlots: maxSlot + 1,
				globalSlots: globalSlots,
				debug: DiligentDebugMap.Empty,
				metadata: DiligentProgramMetadata.Empty,
				entryArity: 0,
				globalNames: globalNames.ToArray());

			if (!DiligentProgramVerifier.Verify(program, out var verifyErrors))
			{
				var all = new List<string>(errors);

				foreach (var e in verifyErrors)
					all.Add(e.ToString());

				return new AssembleResult { Success = false, Errors = all.ToArray() };
			}

			return new AssembleResult { Success = true, Program = program, Errors = new string[0] };
		}

		#region Directives

		private static void ParseDirective(
			string raw,
			int lineNo,
			List<string> errors,
			ref ushort version,
			ref bool versionSeen,
			ref string programName,
			List<DiligentValue> pool,
			List<string> stringTable,
			List<string> globalNames)
		{
			int spaceIndex = raw.IndexOf(' ');

			string keyword = spaceIndex < 0 ? raw : raw.Substring(0, spaceIndex);
			string rest = spaceIndex < 0 ? string.Empty : raw.Substring(spaceIndex + 1).Trim();

			switch (keyword)
			{
				case ".version":
					if (ushort.TryParse(rest, out var v))
					{
						version = v;

						versionSeen = true;
					}
					else
					{
						errors.Add($"{lineNo}: INVALID .version '{rest}'");
					}
					break;

				case ".program":
					programName = rest;

					break;

				case ".const":
					ParseConst(rest, lineNo, pool, errors);

					break;

				case ".str":
					ParseIndexedString(rest, lineNo, stringTable, ".str", errors);

					break;

				case ".global":
					ParseGlobal(rest, lineNo, globalNames, errors);

					break;

				default:
					errors.Add($"{lineNo}: UNKNOWN DIRECTIVE '{keyword}'");

					break;
			}
		}

		private static void ParseConst(
			string rest,
			int lineNo,
			List<DiligentValue> pool,
			List<string> errors)
		{
			// form: #N = literal   (N is advisory; index = pool.Count)
			int eq = rest.IndexOf('=');

			if (eq < 0)
			{
				errors.Add($"{lineNo}: MALFORMED .const (expected '#N = value')");

				return;
			}

			string literal = rest.Substring(eq + 1).Trim();

			if (!TryParseValueLiteral(literal, out var value))
			{
				errors.Add($"{lineNo}: INVALID CONST LITERAL '{literal}'");

				return;
			}

			pool.Add(value);
		}

		private static void ParseIndexedString(
			string rest,
			int lineNo,
			List<string> table,
			string directive,
			List<string> errors)
		{
			int eq = rest.IndexOf('=');

			if (eq < 0)
			{
				errors.Add($"{lineNo}: MALFORMED {directive} (expected '$N = \"text\"')");

				return;
			}

			string literal = rest.Substring(eq + 1).Trim();

			if (!TryParseStringLiteral(literal, out string value))
			{
				errors.Add($"{lineNo}: INVALID STRING LITERAL '{literal}'");

				return;
			}

			table.Add(value);
		}

		private static void ParseGlobal(
			string rest,
			int lineNo,
			List<string> globalNames,
			List<string> errors)
		{
			// form: gN = "name"  (N = global slot index)
			int eq = rest.IndexOf('=');

			if (eq < 0)
			{
				errors.Add($"{lineNo}: MALFORMED .global (expected 'gN = \"name\"')");

				return;
			}

			string indexText = rest.Substring(0, eq).Trim(); // "gN"

			if (!indexText.StartsWith("g")
				|| !int.TryParse(indexText.Substring(1), out int index))
			{
				errors.Add($"{lineNo}: INVALID .global INDEX '{indexText}'");

				return;
			}

			string literal = rest.Substring(eq + 1).Trim();

			if (!TryParseStringLiteral(literal, out string name))
			{
				errors.Add($"{lineNo}: INVALID .global NAME '{literal}'");

				return;
			}

			while (globalNames.Count <= index)
				globalNames.Add(null);

			globalNames[index] = name;
		}

		#endregion

		#region Instructions

		private static DiligentInstruction? ParseInstruction(
			string raw,
			int lineNo,
			int codeIndex,
			List<(int codeIndex, int operandSlot, string label, int line)> patches,
			List<string> errors)
		{
			int spaceIndex = raw.IndexOf(' ');

			string mnemonic = spaceIndex < 0 ? raw : raw.Substring(0, spaceIndex);
			string operandsText = spaceIndex < 0 ? string.Empty : raw.Substring(spaceIndex + 1).Trim();

			if (!DiligentMnemonics.TryParse(mnemonic, out var opcode))
			{
				errors.Add($"{lineNo}: UNKNOWN MNEMONIC '{mnemonic}'");

				return null;
			}

			var operandTokens = SplitOperands(operandsText);

			var operands = new DiligentOperand[3];

			int parsedCount = 0;

			for (int t = 0; t < operandTokens.Length && t < 3; t++)
			{
				string token = operandTokens[t];

				if (token.StartsWith("@") && !token.Substring(1).All(char.IsDigit))
				{
					// label reference
					string label = token.Substring(1);

					patches.Add((codeIndex, t, label, lineNo));

					operands[t] = DiligentOperand.Address(-1);

					parsedCount++;

					continue;
				}

				if (!TryParseOperand(token, out var operand))
				{
					errors.Add($"{lineNo}: INVALID OPERAND '{token}'");

					return null;
				}

				operands[t] = operand;

				parsedCount++;
			}

			return new DiligentInstruction(
				opcode,
				operands[0],
				parsedCount > 1 ? operands[1] : DiligentOperand.None,
				parsedCount > 2 ? operands[2] : DiligentOperand.None);
		}

		private static string[] SplitOperands(string operandsText)
		{
			if (string.IsNullOrWhiteSpace(operandsText))
				return new string[0];

			var parts = operandsText.Split(',');

			for (int i = 0; i < parts.Length; i++)
				parts[i] = parts[i].Trim();

			return parts;
		}

		private static bool TryParseOperand(string token, out DiligentOperand operand)
		{
			operand = DiligentOperand.None;

			if (token.Length == 0)
				return false;

			char prefix = token[0];

			if (prefix == 's' || prefix == 'g' || prefix == 'u' || prefix == '#' || prefix == '@' || prefix == 'b')
			{
				if (!int.TryParse(token.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int index))
					return false;

				switch (prefix)
				{
					case 's': operand = DiligentOperand.Slot(index); return true;
					case 'g': operand = DiligentOperand.GlobalSlot(index); return true;
					case 'u': operand = DiligentOperand.Upvalue(index); return true;
					case '#': operand = DiligentOperand.Const(index); return true;
					case '@': operand = DiligentOperand.Address(index); return true;
					case 'b': operand = DiligentOperand.Binding(index); return true;
				}
			}

			// plain inline int (may be negative)
			if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int inline))
			{
				operand = DiligentOperand.Inline(inline);

				return true;
			}

			return false;
		}

		private static void TrackMaxSlot(in DiligentInstruction instruction, ref int maxSlot)
		{
			Track(instruction.A, ref maxSlot);
			Track(instruction.B, ref maxSlot);
			Track(instruction.C, ref maxSlot);

			void Track(in DiligentOperand operand, ref int max)
			{
				if (operand.Kind == EDiligentOperandKind.Slot && operand.Value > max)
					max = operand.Value;
			}
		}

		private static void TrackMaxGlobal(in DiligentInstruction instruction, ref int maxGlobal)
		{
			Track(instruction.A, ref maxGlobal);
			Track(instruction.B, ref maxGlobal);
			Track(instruction.C, ref maxGlobal);

			void Track(in DiligentOperand operand, ref int max)
			{
				if (operand.Kind == EDiligentOperandKind.GlobalSlot && operand.Value > max)
					max = operand.Value;
			}
		}

		private static void ResolvePatches(
			List<DiligentInstruction> instructions,
			List<(int codeIndex, int operandSlot, string label, int line)> patches,
			Dictionary<string, int> labels,
			List<string> errors)
		{
			foreach (var (codeIndex, operandSlot, label, line) in patches)
			{
				if (!labels.TryGetValue(label, out int address))
				{
					errors.Add($"{line}: UNRESOLVED LABEL '{label}'");

					continue;
				}

				var instruction = instructions[codeIndex];

				var target = DiligentOperand.Address(address);

				switch (operandSlot)
				{
					case 0: instruction.A = target; break;
					case 1: instruction.B = target; break;
					case 2: instruction.C = target; break;
				}

				instructions[codeIndex] = instruction;
			}
		}

		#endregion

		#region Literals

		private static bool TryParseValueLiteral(string literal, out DiligentValue value)
		{
			value = DiligentValue.Null;

			if (literal == "true")
			{
				value = DiligentValue.FromBool(true);

				return true;
			}

			if (literal == "false")
			{
				value = DiligentValue.FromBool(false);

				return true;
			}

			if (literal == "null")
				return true;

			if (literal.StartsWith("\""))
				return TryParseStringLiteral(literal, out string s)
					&& (value = DiligentValue.FromString(s)).Kind == EDiligentValueKind.String;

			// long: N_L / Nl
			if (literal.EndsWith("L") || literal.EndsWith("l"))
			{
				if (long.TryParse(literal.Substring(0, literal.Length - 1),
					NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
				{
					value = DiligentValue.FromLong(l);

					return true;
				}
			}

			// float: contains '.' or ends with 'f'
			if (literal.EndsWith("f") || literal.EndsWith("F") || literal.IndexOf('.') >= 0)
			{
				string trimmed = (literal.EndsWith("f") || literal.EndsWith("F"))
					? literal.Substring(0, literal.Length - 1)
					: literal;

				if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
				{
					value = DiligentValue.FromFloat(d);

					return true;
				}
			}

			if (int.TryParse(literal, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i))
			{
				value = DiligentValue.FromInt(i);

				return true;
			}

			if (long.TryParse(literal, NumberStyles.Integer, CultureInfo.InvariantCulture, out long ll))
			{
				value = DiligentValue.FromLong(ll);

				return true;
			}

			return false;
		}

		private static bool TryParseStringLiteral(string literal, out string value)
		{
			value = null;

			if (literal.Length < 2 || literal[0] != '"' || literal[literal.Length - 1] != '"')
				return false;

			var sb = new StringBuilder(literal.Length);

			for (int i = 1; i < literal.Length - 1; i++)
			{
				char c = literal[i];

				if (c == '\\' && i + 1 < literal.Length - 1)
				{
					char next = literal[++i];

					switch (next)
					{
						case 'n': sb.Append('\n'); break;
						case 't': sb.Append('\t'); break;
						case 'r': sb.Append('\r'); break;
						case '"': sb.Append('"'); break;
						case '\\': sb.Append('\\'); break;
						default: sb.Append(next); break;
					}
				}
				else
				{
					sb.Append(c);
				}
			}

			value = sb.ToString();

			return true;
		}

		#endregion

		#region Helpers

		private static string StripComment(string line)
		{
			// '--' and '//' comments, but not inside string literals.
			bool inString = false;

			for (int i = 0; i + 1 < line.Length; i++)
			{
				char c = line[i];

				if (c == '"' && (i == 0 || line[i - 1] != '\\'))
					inString = !inString;

				if (!inString
					&& ((c == '-' && line[i + 1] == '-') || (c == '/' && line[i + 1] == '/')))
				{
					return line.Substring(0, i);
				}
			}

			return line;
		}

		private static bool IsIdentifier(string text)
		{
			if (string.IsNullOrEmpty(text) || !(char.IsLetter(text[0]) || text[0] == '_'))
				return false;

			foreach (char c in text)
			{
				if (!char.IsLetterOrDigit(c) && c != '_')
					return false;
			}

			return true;
		}

		#endregion
	}
}
