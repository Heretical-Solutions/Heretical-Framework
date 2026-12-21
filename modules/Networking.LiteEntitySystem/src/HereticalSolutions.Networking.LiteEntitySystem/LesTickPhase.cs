namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// The declared tick phases a tick-driver composition exposes around the
	/// replication manager update and the universe's scheduled tick.
	/// </summary>
	public enum LesTickPhase
	{
		/// <summary>
		/// Fires after the replication manager update completed: inputs promoted,
		/// requests processed, and network-object logic executed.
		/// </summary>
		AfterManagerUpdate,

		/// <summary>
		/// Fires before the universe's scheduled tick: the point where validated
		/// commands apply at the structural boundary.
		/// </summary>
		BeforeUniversePhase,

		/// <summary>
		/// Fires after the universe's scheduled tick: the publication phase, where
		/// drained change records become replicated state before the replication
		/// library sends state.
		/// </summary>
		AfterUniversePhase,
	}
}