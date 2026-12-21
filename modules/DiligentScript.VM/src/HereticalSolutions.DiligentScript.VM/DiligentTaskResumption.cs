namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Suspension behind an async host call: completes when the Task
	/// completes; the result lands in the fiber's destination slot.
	/// </summary>
	public sealed class DiligentTaskResumption : IDiligentResumption
	{
		private readonly System.Threading.Tasks.Task<DiligentValue> task;

		private readonly int destinationSlot;

		public DiligentTaskResumption(
			System.Threading.Tasks.Task<DiligentValue> task,
			int destinationSlot)
		{
			this.task = task;

			this.destinationSlot = destinationSlot;
		}

		public EDiligentFiberState SuspensionState => EDiligentFiberState.SuspendedTask;

		public bool Poll(IDiligentClock clock, DiligentFiber fiber)
			=> task.IsCompleted;

		public void Complete(DiligentFiber fiber, DiligentExecutionContext context)
		{
			if (task.IsCanceled)
				throw context.Fault($"ASYNC CALL CANCELED (binding task)");

			if (task.IsFaulted)
			{
				var inner = task.Exception?.InnerException;

				throw context.Fault(
					$"ASYNC CALL FAILED: {inner?.GetType().Name ?? "Exception"}: {inner?.Message ?? task.Exception?.Message}");
			}

			if (destinationSlot >= 0)
				fiber.CurrentSlots[destinationSlot] = task.Result;
		}
	}
}
