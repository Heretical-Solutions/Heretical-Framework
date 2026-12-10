namespace HereticalSolutions.FloatingOrigin
{
	/// <summary>
	/// The phase of a rebase notification.
	/// </summary>
	public enum ERebasePhase
	{
		/// <summary>
		/// Before the offset changes. Consumers snapshot state that must
		/// survive the rebase. The offset is still
		/// <see cref="RebaseArgs.PreviousOffset"/>.
		/// </summary>
		Prepare = 0,

		/// <summary>
		/// The offset has just been updated
		/// (<see cref="RebaseArgs.NewOffset"/>); presentation-space objects
		/// must be moved by <c>-<see cref="RebaseArgs.Delta"/></c> so their
		/// global position stays fixed.
		/// </summary>
		Apply = 1,

		/// <summary>
		/// All moves are done. Consumers resume normal operation.
		/// </summary>
		Settled = 2,
	}
}
