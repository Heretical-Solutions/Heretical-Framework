namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// Represents the state of a timer.
	/// </summary>
	public enum ETimerState
	{
		/// <summary>
		/// The timer is inactive (initial state, and the state after reset or abort).
		/// </summary>
		INACTIVE,

		/// <summary>
		/// The timer is running.
		/// </summary>
		STARTED,

		/// <summary>
		/// The timer is paused; progress is preserved.
		/// </summary>
		PAUSED,

		/// <summary>
		/// The timer has finished (elapsed reached duration, or Finish was called).
		/// </summary>
		FINISHED,
	}
}
