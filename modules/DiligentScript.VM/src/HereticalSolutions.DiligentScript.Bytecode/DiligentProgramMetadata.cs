namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// Tooling/runtime metadata about a program: declared script events,
	/// object shapes, and functions. Not required for the core opcodes that
	/// don't touch these features.
	/// </summary>
	public sealed class DiligentProgramMetadata
	{
		public static readonly DiligentProgramMetadata Empty = new DiligentProgramMetadata();

		/// <summary>Script-declared events (process-local). The machine creates
		/// local event bindings for these at load, indexed after the host's
		/// events (binding id = hostEventCount + localIndex).</summary>
		public string[] DeclaredEvents = new string[0];

		/// <summary>Script-declared object shapes (NEWOBJ targets).</summary>
		public DiligentShapeInfo[] DeclaredShapes = new DiligentShapeInfo[0];

		/// <summary>Script functions (per-function arity for the call ABI).</summary>
		public DiligentFunctionInfo[] Functions = new DiligentFunctionInfo[0];

		public int IndexOfShape(string shapeName)
		{
			for (int i = 0; i < DeclaredShapes.Length; i++)
			{
				if (DeclaredShapes[i].Name == shapeName)
					return i;
			}

			return -1;
		}

		public int GetFunctionArity(int address, int fallback)
		{
			for (int i = 0; i < Functions.Length; i++)
			{
				if (Functions[i].Address == address)
					return Functions[i].Arity;
			}

			return fallback;
		}
	}
}
