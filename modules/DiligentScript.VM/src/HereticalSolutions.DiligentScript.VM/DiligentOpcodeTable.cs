using System;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// One opcode's implementation. Receives the decoded instruction and the
	/// execution context. One handler per opcode — no chains, no strings.
	/// </summary>
	public delegate EDiligentHandlerResult DiligentOpcodeHandler(
		ref DiligentInstruction instruction,
		DiligentExecutionContext context);

	/// <summary>
	/// The dispatch table: opcode-indexed handler array, frozen at host build
	/// time. No chain-of-responsibility dispatch:
	/// <list type="bullet">
	/// <item><see cref="Register"/> adds a handler for an opcode with no handler.</item>
	/// <item><see cref="Replace"/> explicitly overrides an existing handler.</item>
	/// <item><see cref="RegisterCustom"/> adds handlers in the permanent custom
	/// range 0x8000–0xFFFF.</item>
	/// </list>
	/// Resolution happens once here, never per instruction.
	/// </summary>
	public sealed class DiligentOpcodeTable
	{
		public const ushort CustomRangeStart = 0x8000;

		private readonly DiligentOpcodeHandler[] handlers =
			new DiligentOpcodeHandler[ushort.MaxValue + 1];

		private bool frozen;

		public void Register(EDiligentOpcode opcode, DiligentOpcodeHandler handler)
		{
			ThrowIfFrozen();

			if (handlers[(int)opcode] != null)
				throw new InvalidOperationException(
					$"OPCODE {opcode} ALREADY HAS A HANDLER (use Replace to override)");

			handlers[(int)opcode] = handler;
		}

		public void Replace(EDiligentOpcode opcode, DiligentOpcodeHandler handler)
		{
			ThrowIfFrozen();

			handlers[(int)opcode] = handler;
		}

		public void RegisterCustom(ushort customCode, DiligentOpcodeHandler handler)
		{
			ThrowIfFrozen();

			if (customCode < CustomRangeStart)
				throw new InvalidOperationException(
					$"CUSTOM OPCODES MUST BE >= 0x{CustomRangeStart:X4} (got 0x{customCode:X4})");

			handlers[customCode] = handler;
		}

		public bool HasHandler(EDiligentOpcode opcode)
			=> handlers[(int)opcode] != null;

		public DiligentOpcodeHandler Get(ushort code)
			=> handlers[code];

		/// <summary>Freeze the table for execution. Tables are shared across
		/// all processes of a host — freeze once, dispatch everywhere.</summary>
		public void Freeze()
		{
			frozen = true;
		}

		public bool IsFrozen => frozen;

		private void ThrowIfFrozen()
		{
			if (frozen)
				throw new InvalidOperationException("OPCODE TABLE IS FROZEN");
		}
	}
}
