namespace HereticalSolutions.FSM
{
	/// <summary>
	/// Identifies which phase of a transition is reporting progress.
	/// </summary>
	public enum ETransitionPhase
	{
		/// <summary>
		/// The previous state is being exited.
		/// </summary>
		EXIT,

		/// <summary>
		/// The next state is being entered.
		/// </summary>
		ENTER,
	}
}
