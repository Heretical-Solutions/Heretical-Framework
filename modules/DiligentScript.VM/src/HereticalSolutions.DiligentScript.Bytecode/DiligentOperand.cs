namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// One instruction operand: a kind tag + an int payload
	/// (slot index / pool index / address / inline value / binding id).
	/// </summary>
	public readonly struct DiligentOperand
	{
		public readonly EDiligentOperandKind Kind;

		public readonly int Value;

		public DiligentOperand(
			EDiligentOperandKind kind,
			int value)
		{
			Kind = kind;

			Value = value;
		}

		public static readonly DiligentOperand None =
			new DiligentOperand(EDiligentOperandKind.None, 0);

		public static DiligentOperand Slot(int index)
			=> new DiligentOperand(EDiligentOperandKind.Slot, index);

		public static DiligentOperand GlobalSlot(int index)
			=> new DiligentOperand(EDiligentOperandKind.GlobalSlot, index);

		public static DiligentOperand Upvalue(int index)
			=> new DiligentOperand(EDiligentOperandKind.Upvalue, index);

		public static DiligentOperand Const(int index)
			=> new DiligentOperand(EDiligentOperandKind.Const, index);

		public static DiligentOperand Address(int instructionIndex)
			=> new DiligentOperand(EDiligentOperandKind.Address, instructionIndex);

		public static DiligentOperand Inline(int value)
			=> new DiligentOperand(EDiligentOperandKind.InlineInt, value);

		public static DiligentOperand Binding(int bindingId)
			=> new DiligentOperand(EDiligentOperandKind.BindingId, bindingId);

		public override string ToString()
		{
			switch (Kind)
			{
				case EDiligentOperandKind.None: return "_";
				case EDiligentOperandKind.Slot: return $"s{Value}";
				case EDiligentOperandKind.GlobalSlot: return $"g{Value}";
				case EDiligentOperandKind.Upvalue: return $"u{Value}";
				case EDiligentOperandKind.Const: return $"#{Value}";
				case EDiligentOperandKind.Address: return $"@{Value}";
				case EDiligentOperandKind.BindingId: return $"b{Value}";
				default: return Value.ToString();
			}
		}
	}
}
