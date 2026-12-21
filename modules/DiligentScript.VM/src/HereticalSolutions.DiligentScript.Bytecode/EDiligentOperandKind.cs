namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// What an instruction operand refers to.
	/// </summary>
	public enum EDiligentOperandKind : byte
	{
		None = 0,

		/// <summary>Frame slot index.</summary>
		Slot,

		/// <summary>Process global frame slot index.</summary>
		GlobalSlot,

		/// <summary>Captured upvalue index (handler/closure fibers).</summary>
		Upvalue,

		/// <summary>Constant pool index.</summary>
		Const,

		/// <summary>Instruction address (jump target / function address).</summary>
		Address,

		/// <summary>Small integer carried inline in the operand.</summary>
		InlineInt,

		/// <summary>Host binding table id (functions / events).</summary>
		BindingId
	}
}
