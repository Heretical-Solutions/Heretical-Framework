namespace HereticalSolutions.FSM
{
	/// <summary>
	/// Serializable data transfer object for a transition definition.
	/// </summary>
	/// <typeparam name="TKey">The key type used by the state machine.</typeparam>
	public struct STransitionDTO<TKey>
	{
		/// <summary>
		/// Unique identifier for this transition.
		/// </summary>
		public TKey TransitionID;

		/// <summary>
		/// Key of the state the machine must be in for this transition
		/// to be valid.
		/// </summary>
		public TKey FromStateKey;

		/// <summary>
		/// Key of the state the machine transitions to.
		/// </summary>
		public TKey ToStateKey;

		/// <summary>
		/// The order in which exit and enter are executed.
		/// </summary>
		public ETransitionOrder Order;

		/// <summary>
		/// Name of the guard, resolved from a guard registry by name.
		/// Null or empty if no guard.
		/// </summary>
		public string GuardName;
	}
}
