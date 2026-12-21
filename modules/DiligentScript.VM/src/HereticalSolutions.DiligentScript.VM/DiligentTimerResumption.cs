namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Suspension behind <c>wait</c>: completes when the clock passes the
	/// deadline. Struct-sized state, no allocations while suspended.
	/// </summary>
	public sealed class DiligentTimerResumption : IDiligentResumption
	{
		private readonly long deadlineMs;

		public DiligentTimerResumption(long deadlineMs)
		{
			this.deadlineMs = deadlineMs;
		}

		public long DeadlineMs => deadlineMs;

		#region IDiligentResumption

		public EDiligentFiberState SuspensionState => EDiligentFiberState.SuspendedTimer;

		public bool Poll(IDiligentClock clock, DiligentFiber fiber)
			=> clock.NowMs >= deadlineMs;

		public void Complete(DiligentFiber fiber, DiligentExecutionContext context)
		{
			// Timers carry no payload.
		}

		#endregion
	}
}
