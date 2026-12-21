namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Suspension behind `await someFiber`: completes when the fiber with the
	/// given id is no longer alive in the owning machine. v1: the await result
	/// is Null (fiber return values are not captured).
	/// </summary>
	public sealed class DiligentFiberJoinResumption : IDiligentResumption
	{
		private readonly DiligentStackMachine machine;

		private readonly int fiberId;

		private readonly int destinationSlot;

		public DiligentFiberJoinResumption(
			DiligentStackMachine machine,
			int fiberId,
			int destinationSlot)
		{
			this.machine = machine;

			this.fiberId = fiberId;

			this.destinationSlot = destinationSlot;
		}

		public EDiligentFiberState SuspensionState => EDiligentFiberState.SuspendedJoin;

		public bool Poll(IDiligentClock clock, DiligentFiber fiber)
		{
			return !machine.TryGetFiber(fiberId, out _);
		}

		public void Complete(DiligentFiber fiber, DiligentExecutionContext context)
		{
			if (destinationSlot >= 0)
			{
				fiber.CurrentSlots[destinationSlot] =
					machine.TryGetFiberExitValue(fiberId, out var value)
						? value
						: DiligentValue.Null;
			}
		}
	}
}
