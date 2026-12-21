using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Lang
{
	/// <summary>
	/// Result of compiling DiligentLang source.
	/// </summary>
	public sealed class DiligentCompilationResult
	{
		public bool Success;

		public DiligentProgram Program;

		public DiligentCompileError[] Errors = new DiligentCompileError[0];

		/// <summary>Optional: the disassembled listing of what was built.</summary>
		public string Listing;
	}
}
