using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// The flyweight binding component: the local Arch component that attaches
	/// one domain entity to one exact intrinsic record. A logical entity carries
	/// zero or one binding; the same binding type is present in every bound
	/// archetype (there is no per-definition binding type).
	/// <para>
	/// The binding pins the record reference, a binding version for
	/// tracking/cache invalidation, and compact suppression metadata keyed by
	/// stable registry-local component ordinals. It never caches effective
	/// component values — that would duplicate the shared payload.
	/// </para>
	/// <para>
	/// Suppression representation: the inline <see cref="SuppressionMask"/>
	/// covers component ordinals 0 through 63; ordinals at or above that
	/// capacity spill into <see cref="SuppressionSpill"/>, a sorted ascending
	/// array that stays null while no spilled suppression exists (an entity
	/// with no suppressions never allocates). Spill arrays are treated as
	/// immutable: the binding is a value type, so struct copies share a spill
	/// array reference; the flyweight surface replaces the array on every
	/// suppression change and never mutates one in place. Consumers must not
	/// mutate a spill array either.
	/// </para>
	/// </summary>
	public readonly struct FlyweightBinding
	{
		/// <summary>The pinned intrinsic record reference (an exact revision).</summary>
		public readonly IntrinsicRef Record;

		/// <summary>
		/// The binding version: advanced when the binding is created, rebound,
		/// or its suppression metadata changes, for tracking and cache
		/// invalidation.
		/// </summary>
		public readonly uint Version;

		/// <summary>
		/// Inline suppression bits: bit <c>n</c> set suppresses the component
		/// with registry-local ordinal <c>n</c> (ordinals 0 through 63).
		/// </summary>
		public readonly ulong SuppressionMask;

		/// <summary>
		/// Suppressed component ordinals at or above the inline capacity,
		/// sorted ascending and unique; null while no spilled suppression
		/// exists. Treat as immutable.
		/// </summary>
		public readonly int[] SuppressionSpill;

		public FlyweightBinding(
			IntrinsicRef record,
			uint version,
			ulong suppressionMask,
			int[] suppressionSpill)
		{
			Record = record;
			Version = version;
			SuppressionMask = suppressionMask;
			SuppressionSpill = suppressionSpill;
		}

		public override string ToString()
		{
			return $"FlyweightBinding({Record} v{Version} mask:0x{SuppressionMask:x} spill:{SuppressionSpill?.Length ?? 0})";
		}
	}
}