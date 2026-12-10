namespace HereticalSolutions.FSM
{
	/// <summary>
	/// Determines the order in which the previous state's exit and the
	/// next state's enter are executed during a transition.
	/// </summary>
	public enum ETransitionOrder
	{
		/// <summary>
		/// Exit the previous state first, then enter the next state.
		/// This is the default and most common ordering.
		/// </summary>
		EXIT_THEN_ENTER,

		/// <summary>
		/// Enter the next state first, then exit the previous state.
		/// The new state's EnterState runs while the old state is still
		/// "current". CurrentState is updated after both complete.
		/// </summary>
		ENTER_THEN_EXIT,

		/// <summary>
		/// Execute both exit and enter concurrently via Task.WhenAll.
		/// Both states are briefly "active" simultaneously. Consumers
		/// must ensure their states tolerate this.
		/// </summary>
		PARALLEL,
	}
}
