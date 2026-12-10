namespace HereticalSolutions.FSM
{
	/// <summary>
	/// Serializable data transfer object for a state machine definition.
	/// Serializers (JSON, Protobuf, YAML, etc.) map this to their format.
	/// The FSM module defines the DTO; the format is the serializer's concern.
	/// </summary>
	/// <typeparam name="TKey">The key type used by the state machine.</typeparam>
	public struct SStateMachineDTO<TKey>
	{
		/// <summary>
		/// Key of the initial state the machine starts in.
		/// </summary>
		public TKey InitialStateKey;

		/// <summary>
		/// All states in the machine.
		/// </summary>
		public SStateDTO<TKey>[] States;

		/// <summary>
		/// All registered transitions.
		/// </summary>
		public STransitionDTO<TKey>[] Transitions;
	}
}
