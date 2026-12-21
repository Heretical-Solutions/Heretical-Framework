namespace HereticalSolutions.Entities.Universe
{
	/// <summary>
	/// The kinds of observable change a domain entity can carry. Entity-level
	/// kinds (spawned, despawned) and component-level structural kinds
	/// (added, removed) describe structural state; the component-written kind
	/// describes a value change on an existing component. Consumers separate
	/// the two classes with <see cref="EntityChangeRecord.IsStructural"/>:
	/// structural records describe membership, value records describe writes.
	/// </summary>
	public enum EEntityChangeKind
	{
		/// <summary>The entity came into existence in its domain (structural).</summary>
		EntitySpawned = 0,

		/// <summary>The entity left its domain; its slot lifetime ended (structural).</summary>
		EntityDespawned = 1,

		/// <summary>A component was added to an existing entity (structural).</summary>
		ComponentAdded = 2,

		/// <summary>A component was removed from an existing entity (structural).</summary>
		ComponentRemoved = 3,

		/// <summary>An existing component's value was written (value change).</summary>
		ComponentChanged = 4,
	}
}