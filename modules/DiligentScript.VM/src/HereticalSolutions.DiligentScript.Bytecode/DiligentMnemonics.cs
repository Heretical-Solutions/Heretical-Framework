using System;
using System.Collections.Generic;

namespace HereticalSolutions.DiligentScript.Bytecode
{
	/// <summary>
	/// The opcode ↔ mnemonic table for the DiligentBytecode text format.
	/// Canonical emission form is the enum name (e.g. <c>ADD_I</c>); the parser
	/// also accepts the dotted reading (<c>ADD.I</c>, <c>add.i</c>) for
	/// ergonomics. Unknown mnemonics parse as hex custom opcodes (<c>0x8000</c>).
	/// </summary>
	public static class DiligentMnemonics
	{
		private static readonly Dictionary<string, EDiligentOpcode> parse =
			new Dictionary<string, EDiligentOpcode>(StringComparer.OrdinalIgnoreCase);

		static DiligentMnemonics()
		{
			foreach (EDiligentOpcode opcode in Enum.GetValues(typeof(EDiligentOpcode)))
			{
				string name = opcode.ToString();

				parse[name] = opcode;

				// Dotted alias: ADD_I → ADD.I
				parse[name.Replace('_', '.')] = opcode;
			}
		}

		public static string ToMnemonic(EDiligentOpcode opcode)
		{
			// Custom range and future codes have no enum name — emit hex.
			if (!Enum.IsDefined(typeof(EDiligentOpcode), opcode))
				return $"0x{(ushort)opcode:X4}";

			return opcode.ToString();
		}

		public static bool TryParse(string text, out EDiligentOpcode opcode)
		{
			if (parse.TryGetValue(text, out opcode))
				return true;

			if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
				&& ushort.TryParse(
					text.Substring(2),
					System.Globalization.NumberStyles.HexNumber,
					System.Globalization.CultureInfo.InvariantCulture,
					out ushort custom))
			{
				opcode = (EDiligentOpcode)custom;

				return true;
			}

			opcode = default;

			return false;
		}
	}
}
