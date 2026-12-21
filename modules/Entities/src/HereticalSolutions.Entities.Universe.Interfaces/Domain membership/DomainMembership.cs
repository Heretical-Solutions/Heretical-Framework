using System;

namespace HereticalSolutions.Entities.Universe
{
	/// <summary>
	/// One canonical entity's membership record in one domain: the canonical
	/// reference, the owning domain id, the full domain entity reference
	/// (slot id, generation, and world — as issued by the domain's entity
	/// manager), the membership lifecycle state, and the membership operation
	/// token. The operation token advances whenever the membership record is
	/// replaced (for example a detach followed by a re-attach), so a delayed
	/// operation carrying an older token can never modify the newer
	/// membership.
	/// </summary>
	public readonly struct DomainMembership : IEquatable<DomainMembership>
	{
		/// <summary>The canonical entity this membership belongs to.</summary>
		public readonly UniverseEntityRef Entity;

		/// <summary>The domain holding this membership.</summary>
		public readonly int DomainId;

		/// <summary>
		/// The full domain entity reference (slot id, generation, and world)
		/// issued by the domain's entity manager.
		/// </summary>
		public readonly EntityRef DomainRef;

		/// <summary>The membership lifecycle state.</summary>
		public readonly EDomainMembershipState State;

		/// <summary>
		/// Monotonic per-universe operation token identifying this membership
		/// record; replaced memberships carry a different token.
		/// </summary>
		public readonly long OperationToken;

		public DomainMembership(
			UniverseEntityRef entity,
			int domainId,
			EntityRef domainRef,
			EDomainMembershipState state,
			long operationToken)
		{
			Entity = entity;
			DomainId = domainId;
			DomainRef = domainRef;
			State = state;
			OperationToken = operationToken;
		}

		public bool Equals(DomainMembership other)
		{
			return Entity == other.Entity
				&& DomainId == other.DomainId
				&& DomainRef == other.DomainRef
				&& State == other.State
				&& OperationToken == other.OperationToken;
		}

		public override bool Equals(object obj)
		{
			return obj is DomainMembership other && Equals(other);
		}

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = Entity.GetHashCode();
				hash = (hash * 397) ^ DomainId;
				hash = (hash * 397) ^ DomainRef.GetHashCode();
				hash = (hash * 397) ^ (int)State;
				hash = (hash * 397) ^ (int)(OperationToken ^ (OperationToken >> 32));
				return hash;
			}
		}

		public static bool operator ==(DomainMembership left, DomainMembership right) => left.Equals(right);

		public static bool operator !=(DomainMembership left, DomainMembership right) => !left.Equals(right);

		public override string ToString()
		{
			return $"Membership({Entity} -> D{DomainId}:{DomainRef}, {State}, token {OperationToken})";
		}
	}
}