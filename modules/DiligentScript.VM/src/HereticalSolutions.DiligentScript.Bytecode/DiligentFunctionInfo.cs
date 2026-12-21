namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// One declared script function: its entry address and parameter count.
	/// Drives the SCALL/INVOKE argument-copy ABI (per-function arity).
	/// </summary>
	public readonly struct DiligentFunctionInfo
	{
		public DiligentFunctionInfo(int address, int arity)
		{
			Address = address;

			Arity = arity;
		}

		public int Address { get; }

		public int Arity { get; }
	}
}
