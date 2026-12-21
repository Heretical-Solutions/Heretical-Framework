namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Suspension behind `join(child)` / `await childProcess`: completes when
	/// the child process halts; the child's exit code lands in the
	/// destination slot.
	/// </summary>
	public sealed class DiligentJoinResumption : IDiligentResumption
	{
		private readonly DiligentStackMachine child;

		private readonly int destinationSlot;

		public DiligentJoinResumption(
			DiligentStackMachine child,
			int destinationSlot)
		{
			this.child = child;

			this.destinationSlot = destinationSlot;
		}

		public EDiligentFiberState SuspensionState => EDiligentFiberState.SuspendedJoin;

		public bool Poll(IDiligentClock clock, DiligentFiber fiber)
		{
			return child.Status == EDiligentExecutionStatus.Finished
				|| child.Status == EDiligentExecutionStatus.Faulted;
		}

		public void Complete(DiligentFiber fiber, DiligentExecutionContext context)
		{
			if (destinationSlot >= 0)
				fiber.CurrentSlots[destinationSlot] = child.ExitCode;
		}
	}
}
