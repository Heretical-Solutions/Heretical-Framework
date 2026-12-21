namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Hard per-pass budgets of the scheduler (spec §4.3 step 5). A teleport
	/// produces a large desired-set delta but still only
	/// <see cref="MaxOpsStartedPerPass"/> new ops — same discipline as
	/// <c>GridWorldStreamer</c>.
	/// </summary>
	public sealed class StreamingBudgets
	{
		private int maxOpsStartedPerPass = 8;
		private int maxInFlight = 8;
		private long maxNewBytesPerPass = 64L * 1024L * 1024L;
		private double maxMainThreadMsPerPass = 2.0;

		/// <summary>Hard cap on ops STARTED per pass.</summary>
		public int MaxOpsStartedPerPass
		{
			get => maxOpsStartedPerPass;
			set => maxOpsStartedPerPass = value < 1 ? 1 : value;
		}

		/// <summary>Hard cap on simultaneously in-flight ops.</summary>
		public int MaxInFlight
		{
			get => maxInFlight;
			set => maxInFlight = value < 1 ? 1 : value;
		}

		/// <summary>Hard cap on new reserved bytes per pass.</summary>
		public long MaxNewBytesPerPass
		{
			get => maxNewBytesPerPass;
			set => maxNewBytesPerPass = value < 0 ? 0 : value;
		}

		/// <summary>
		/// Soft cap on main-thread milliseconds per pass; checked BEFORE
		/// starting each op (an op that overruns does not block the next
		/// pass's budget).
		/// </summary>
		public double MaxMainThreadMsPerPass
		{
			get => maxMainThreadMsPerPass;
			set => maxMainThreadMsPerPass = value < 0 ? 0 : value;
		}
	}
}
