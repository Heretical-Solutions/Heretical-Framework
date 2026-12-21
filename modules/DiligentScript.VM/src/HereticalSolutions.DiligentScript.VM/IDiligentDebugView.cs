namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Debug access to a process: fiber snapshots, breakpoints, trace ring.
	/// All snapshot APIs allocate — inspection-only, never in the hot loop.
	/// </summary>
	public interface IDiligentDebugView
	{
		/// <summary>Current fiber snapshots (state, PC, disasm, location).</summary>
		DiligentFiberSnapshot[] Fibers { get; }

		/// <summary>Copy a fiber's frame slots.</summary>
		DiligentValue[] GetFiberSlots(int fiberId);

		/// <summary>Set a breakpoint predicate (machine, fiberId, pc) → hit.
		/// The process pauses when any instruction matches.</summary>
		void SetBreakpoint(System.Func<DiligentStackMachine, int, int, bool> predicate);

		void ClearBreakpoints();

		/// <summary>Raised when a breakpoint pauses the process (fiberId, pc).</summary>
		event System.Action<int, int> OnBreakpointHit;

		/// <summary>The last executed instructions (most recent last).</summary>
		string[] GetTrace(int count);
	}
}
