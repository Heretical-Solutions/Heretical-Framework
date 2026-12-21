namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Default <see cref="IDiligentDebugView"/> over a machine.
	/// </summary>
	public sealed class DiligentDebugView : IDiligentDebugView
	{
		private readonly DiligentStackMachine machine;

		public DiligentDebugView(DiligentStackMachine machine)
		{
			this.machine = machine;
		}

		public DiligentFiberSnapshot[] Fibers => machine.SnapshotFibers();

		public DiligentValue[] GetFiberSlots(int fiberId)
			=> machine.SnapshotFiberSlots(fiberId);

		public void SetBreakpoint(System.Func<DiligentStackMachine, int, int, bool> predicate)
		{
			machine.breakpointPredicate = predicate;
		}

		public void ClearBreakpoints()
		{
			machine.breakpointPredicate = null;
		}

		public event System.Action<int, int> OnBreakpointHit
		{
			add => machine.OnBreakpointHit += value;
			remove => machine.OnBreakpointHit -= value;
		}

		public string[] GetTrace(int count) => machine.GetTrace(count);
	}
}
