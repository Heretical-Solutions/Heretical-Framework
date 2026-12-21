using System;

namespace HereticalSolutions.Entities.Universe
{
	/// <summary>
	/// The universe-local captured record of one canonical entity: the full
	/// reference, the retained spawn scope, the primary domain, and every
	/// membership record the entity held at capture. The membership array is
	/// sorted by domain id so capture and comparison are deterministic
	/// (stable iteration ordering); under the capture barrier every captured
	/// membership is Active, because captures with in-flight Creating or
	/// Detaching memberships are rejected. Domain-native entity state lives in
	/// the per-domain world snapshots a universe snapshot composes, not here.
	/// </summary>
	public readonly struct CanonicalEntitySnapshot : IEquatable<CanonicalEntitySnapshot>
	{
		/// <summary>The captured canonical reference.</summary>
		public readonly UniverseEntityRef Entity;

		/// <summary>The spawn scope retained at canonical spawn.</summary>
		public readonly EEntityScope Scope;

		/// <summary>The primary domain id of the captured record.</summary>
		public readonly int PrimaryDomainId;

		/// <summary>
		/// The captured membership records, sorted by domain id. Never null.
		/// </summary>
		public readonly DomainMembership[] Memberships;

		public CanonicalEntitySnapshot(
			UniverseEntityRef entity,
			EEntityScope scope,
			int primaryDomainId,
			DomainMembership[] memberships)
		{
			Entity = entity;
			Scope = scope;
			PrimaryDomainId = primaryDomainId;
			Memberships = memberships ?? Array.Empty<DomainMembership>();
		}

		public bool Equals(CanonicalEntitySnapshot other)
		{
			return Entity == other.Entity
				&& Scope == other.Scope
				&& PrimaryDomainId == other.PrimaryDomainId
				&& Memberships.Length == other.Memberships.Length
				&& MembershipsAreEqual(Memberships, other.Memberships);
		}

		public override bool Equals(object obj)
		{
			return obj is CanonicalEntitySnapshot other && Equals(other);
		}

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = Entity.GetHashCode();
				hash = (hash * 397) ^ (int)Scope;
				hash = (hash * 397) ^ PrimaryDomainId;
				for (int i = 0; i < Memberships.Length; i++)
					hash = (hash * 397) ^ Memberships[i].GetHashCode();
				return hash;
			}
		}

		public static bool operator ==(CanonicalEntitySnapshot left, CanonicalEntitySnapshot right) => left.Equals(right);

		public static bool operator !=(CanonicalEntitySnapshot left, CanonicalEntitySnapshot right) => !left.Equals(right);

		public override string ToString()
		{
			return $"CanonicalSnapshot({Entity}, scope {Scope}, primary D{PrimaryDomainId}, {Memberships.Length} memberships)";
		}

		private static bool MembershipsAreEqual(DomainMembership[] left, DomainMembership[] right)
		{
			for (int i = 0; i < left.Length; i++)
				if (left[i] != right[i])
					return false;

			return true;
		}
	}
}