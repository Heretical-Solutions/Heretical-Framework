namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Per-process capability flags and budgets — the sandbox wall
	/// Enforced by the machine and by the relevant handlers.
	/// </summary>
	public sealed class DiligentProcessOptions
	{
		public static readonly DiligentProcessOptions Default = new DiligentProcessOptions();

		/// <summary>Whether this process may spawn child processes (SPAWN).</summary>
		public bool AllowSpawn = true;

		/// <summary>Whether this process may suspend (wait/await/yield).</summary>
		public bool AllowAwait = true;

		/// <summary>Whether this process may emit events.</summary>
		public bool AllowEmit = true;

		/// <summary>Max call-frame depth per fiber (0 = unlimited).</summary>
		public int MaxCallDepth = 64;

		/// <summary>Max values on a fiber's value stack (0 = unlimited).</summary>
		public int MaxStackValues = 1024;

		/// <summary>Max list length (0 = unlimited).</summary>
		public int MaxListLength = 1 << 20;

		/// <summary>Max instructions per Tick when budgeted (0 = unlimited).</summary>
		public int MaxInstructionsPerTick = 0;

		/// <summary>Trace each executed instruction via the logger (verbose).</summary>
		public bool TraceInstructions = false;
	}
}
