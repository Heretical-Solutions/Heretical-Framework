using System;

namespace HereticalSolutions.Entities.Universe
{
	/// <summary>
	/// One observed change to a domain entity: which entity, which component
	/// (when the kind is component-level), what kind of change, and the
	/// tracker's monotonic ordering sequence. Records are produced by a change
	/// tracker under its declared policy and consumed by projections and
	/// replication: they tell a consumer WHAT changed, never carrying component
	/// payloads. A consumer re-reads current values from authoritative storage
	/// when it needs them, so a record can never freeze a stale value.
	/// <para>
	/// Records describe observations of one domain manager's storage. A record
	/// for an entity whose lifetime has since ended (despawned, or destroyed
	/// outside the tracking paths) is stale: consumers validate liveness and
	/// reference generations before acting, and projection synchronization
	/// ignores records it cannot apply.
	/// </para>
	/// </summary>
	public struct EntityChangeRecord : IEquatable<EntityChangeRecord>
	{
		/// <summary>The domain entity the change concerns.</summary>
		public EntityRef Entity;

		/// <summary>
		/// The component type the change concerns, or null for entity-level
		/// kinds (spawned, despawned).
		/// </summary>
		public Type ComponentType;

		/// <summary>What changed.</summary>
		public EEntityChangeKind Kind;

		/// <summary>
		/// The producing tracker's monotonic sequence number: records drain in
		/// sequence order, and a gap in a consumer's observed sequences means
		/// records were dropped. The sequence never repeats within a tracker's
		/// lifetime, including across rebases.
		/// </summary>
		public long Sequence;

		/// <summary>
		/// Whether the record describes structural state (membership: spawned,
		/// despawned, component added or removed) rather than a value change.
		/// </summary>
		public bool IsStructural => Kind != EEntityChangeKind.ComponentChanged;

		public bool Equals(EntityChangeRecord other)
		{
			return Entity.Equals(other.Entity)
				&& ComponentType == other.ComponentType
				&& Kind == other.Kind
				&& Sequence == other.Sequence;
		}

		public override bool Equals(object obj)
		{
			return obj is EntityChangeRecord other && Equals(other);
		}

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = Entity.GetHashCode();
				hash = (hash * 397) ^ (ComponentType?.GetHashCode() ?? 0);
				hash = (hash * 397) ^ (int)Kind;
				hash = (hash * 397) ^ Sequence.GetHashCode();
				return hash;
			}
		}

		public static bool operator ==(EntityChangeRecord left, EntityChangeRecord right) => left.Equals(right);

		public static bool operator !=(EntityChangeRecord left, EntityChangeRecord right) => !left.Equals(right);
	}
}