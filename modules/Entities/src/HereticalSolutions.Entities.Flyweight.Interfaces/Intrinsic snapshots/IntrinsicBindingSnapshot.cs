namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// One captured flyweight binding declaration: the bound entity's domain
	/// reference primitives, the exact record reference the binding holds
	/// (registry epoch, slot, generation, and revision — the intrinsic
	/// definition and revision it names are the referenced record's), the
	/// binding version, and the current suppression state (inline mask plus
	/// the out-of-band spill, sorted ascending, null when empty). Bindings
	/// whose record does not resolve are not declared here: they are entity-
	/// local state captured with the entity's component state, not registry
	/// content the snapshot must retain.
	/// </summary>
	public sealed class IntrinsicBindingSnapshot
	{
		/// <summary>The bound entity's domain reference id.</summary>
		public long EntityId;

		/// <summary>The bound entity's domain reference generation.</summary>
		public int EntityGeneration;

		/// <summary>The bound entity's domain reference world id.</summary>
		public int EntityWorldId;

		/// <summary>The referenced record's registry epoch.</summary>
		public uint RecordRegistryEpoch;

		/// <summary>The referenced record's registry slot.</summary>
		public int RecordSlot;

		/// <summary>The referenced record's slot generation.</summary>
		public uint RecordGeneration;

		/// <summary>The referenced record's revision.</summary>
		public uint RecordRevision;

		/// <summary>The binding version at capture time.</summary>
		public uint Version;

		/// <summary>The inline suppression mask (ordinals below the spill threshold).</summary>
		public ulong SuppressionMask;

		/// <summary>The out-of-band suppressed component ordinals, sorted ascending; null when empty.</summary>
		public int[] SuppressionSpill;
	}

	/// <summary>
	/// One captured domain's flyweight binding declarations: the domain id
	/// and every resolvable binding on that domain, sorted by the entity's
	/// domain reference. The declarations close the gap the per-domain world
	/// snapshot leaves open: the world snapshot carries the binding component
	/// state, but not the registry content the bindings reference — this
	/// declaration names exactly which record references the snapshot must
	/// retain and validate.
	/// </summary>
	public sealed class IntrinsicDomainBindingSnapshot
	{
		/// <summary>The captured domain id.</summary>
		public int DomainId;

		/// <summary>The domain's binding declarations, sorted by entity reference.</summary>
		public IntrinsicBindingSnapshot[] Bindings;
	}
}