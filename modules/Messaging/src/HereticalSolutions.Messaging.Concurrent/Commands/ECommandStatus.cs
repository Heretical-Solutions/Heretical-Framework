namespace HereticalSolutions.Messaging.Concurrent
{
	/// <summary>
	/// Lifecycle states of a <see cref="MainThreadCommand"/>.
	/// One-shot machine: QUEUED → IN_PROGRESS → DONE or FAILED, exactly
	/// once.
	/// </summary>
	public enum ECommandStatus
	{
		/// <summary>Enqueued, not yet executed.</summary>
		QUEUED,

		/// <summary>Currently executing.</summary>
		IN_PROGRESS,

		/// <summary>Executed successfully.</summary>
		DONE,

		/// <summary>
		/// Execution threw. <see cref="MainThreadCommand.Error"/> holds the
		/// exception; <see cref="MainThreadCommand.Completion"/> is faulted
		/// with it.
		/// </summary>
		FAILED,
	}
}
