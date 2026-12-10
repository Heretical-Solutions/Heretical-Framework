namespace HereticalSolutions.FSM
{
	/// <summary>
	/// Lifecycle state of a transition request.
	/// </summary>
	public enum ETransitionState
	{
		/// <summary>
		/// Request has been created or recycled but not yet scheduled.
		/// </summary>
		UNINITIALISED,

		/// <summary>
		/// Request has been added to the transition queue.
		/// </summary>
		QUEUED,

		/// <summary>
		/// Request is currently being executed.
		/// </summary>
		IN_PROGRESS,

		/// <summary>
		/// Request completed successfully.
		/// </summary>
		COMPLETED,

		/// <summary>
		/// Request was aborted (guard veto, exception, or cancellation).
		/// </summary>
		ABORTED,
	}
}
