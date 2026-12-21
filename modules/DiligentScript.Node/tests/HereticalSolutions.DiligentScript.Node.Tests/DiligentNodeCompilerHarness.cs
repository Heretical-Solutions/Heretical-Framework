using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	/// <summary>
	/// Test harness for the Node module: the frozen default opcode table the
	/// graph fixtures execute through.
	/// </summary>
	public static class DiligentTestHarness
	{
		public static DiligentOpcodeTable BuildDefaultTable()
		{
			var table = new DiligentOpcodeTable();

			DiligentDefaultOpcodes.Register(table);

			table.Freeze();

			return table;
		}
	}
}