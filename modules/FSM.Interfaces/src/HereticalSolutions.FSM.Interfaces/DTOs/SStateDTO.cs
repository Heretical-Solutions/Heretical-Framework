namespace HereticalSolutions.FSM
{
	/// <summary>
	/// Serializable data transfer object for a single state definition.
	/// </summary>
	/// <typeparam name="TKey">The key type used by the state machine.</typeparam>
	public struct SStateDTO<TKey>
	{
		/// <summary>
		/// Unique key identifying this state within the machine.
		/// </summary>
		public TKey StateKey;

		/// <summary>
		/// Fully qualified type name of the concrete state implementation.
		/// Used by the deserializer to resolve the type via
		/// <see cref="System.Type.GetType(string)"/> or a type registry.
		/// </summary>
		public string StateTypeName;

		/// <summary>
		/// Keys of states that form the child machine, if this is a
		/// hierarchical state. Null or empty if this is a leaf state.
		/// </summary>
		public TKey[] ChildStateKeys;
	}
}
