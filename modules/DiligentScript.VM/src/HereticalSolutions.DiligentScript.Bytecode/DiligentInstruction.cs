namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// One bytecode instruction: opcode + up to three operands
	/// (A = destination/primary, B = secondary, C = tertiary).
	/// </summary>
	public struct DiligentInstruction
	{
		public EDiligentOpcode Op;

		public DiligentOperand A;

		public DiligentOperand B;

		public DiligentOperand C;

		public DiligentInstruction(
			EDiligentOpcode op,
			DiligentOperand a,
			DiligentOperand b,
			DiligentOperand c)
		{
			Op = op;

			A = a;

			B = b;

			C = c;
		}

		public static DiligentInstruction Make(EDiligentOpcode op)
			=> new DiligentInstruction(op, DiligentOperand.None, DiligentOperand.None, DiligentOperand.None);

		public static DiligentInstruction Make(EDiligentOpcode op, DiligentOperand a)
			=> new DiligentInstruction(op, a, DiligentOperand.None, DiligentOperand.None);

		public static DiligentInstruction Make(EDiligentOpcode op, DiligentOperand a, DiligentOperand b)
			=> new DiligentInstruction(op, a, b, DiligentOperand.None);

		public static DiligentInstruction Make(EDiligentOpcode op, DiligentOperand a, DiligentOperand b, DiligentOperand c)
			=> new DiligentInstruction(op, a, b, c);

		public override string ToString()
		{
			if (A.Kind == EDiligentOperandKind.None)
				return Op.ToString();

			if (B.Kind == EDiligentOperandKind.None)
				return $"{Op} {A}";

			if (C.Kind == EDiligentOperandKind.None)
				return $"{Op} {A}, {B}";

			return $"{Op} {A}, {B}, {C}";
		}
	}
}
