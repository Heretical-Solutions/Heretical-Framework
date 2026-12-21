namespace HereticalSolutions.Entities.Universe
{
	/// <summary>
	/// The body of one scheduled universe operation. The scheduler invokes the
	/// body within the operation's resolved phase, after its declared
	/// rendezvous dependencies have completed and within its parallel batch or
	/// on the sequential backbone (when the declaration claims structural
	/// state). The body reads and writes component state through the managers
	/// in <paramref name="context"/> — one manager per declared domain, and no
	/// concurrent access to the universe's canonical or structural state.
	/// <para>
	/// A body that throws is an operation failure: the scheduler isolates it,
	/// records the failure, skips the operation's dependents, and continues the
	/// remaining independent work. The framework does not retry a failed body.
	/// </para>
	/// </summary>
	public delegate void UniverseTickOperationBody(UniverseOperationContext context);
}