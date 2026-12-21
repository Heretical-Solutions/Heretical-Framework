namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Reference to a script function (address inside a program) as a value.
	/// Distinguished from host bindings (which carry a binding-table id in
	/// Numeric with a null Ref).
	/// </summary>
	public sealed class DiligentScriptFunctionRef
	{
		public DiligentScriptFunctionRef(int address)
		{
			Address = address;
		}

		public int Address { get; }

		public override string ToString() => $"fn@{Address}";
	}
}
