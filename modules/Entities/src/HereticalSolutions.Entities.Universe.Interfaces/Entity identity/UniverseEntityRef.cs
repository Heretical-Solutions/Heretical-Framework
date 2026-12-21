using System;

namespace HereticalSolutions.Entities.Universe
{
	/// <summary>
	/// Canonical entity identity across the domains of one entity universe.
	/// The full triple — <see cref="UniverseId"/>, <see cref="Id"/>, and
	/// <see cref="Generation"/> — is the lookup key: <see cref="Id"/> names
	/// the canonical slot, <see cref="Generation"/> distinguishes lifetimes of
	/// a recycled slot (an old reference never resolves after the slot is
	/// reused, even when the numeric id matches), and <see cref="UniverseId"/>
	/// names the issuing universe (a reference from another universe is never
	/// accepted merely because its numeric fields collide).
	///
	/// Canonical identity is separate from every other identity space: domain
	/// entities carry their own full <see cref="EntityRef"/> (slot id,
	/// generation, and world) inside their membership records, and backend
	/// native entity ids are an independent space with no invariant equating
	/// them to canonical slots. There is no universe-agnostic wildcard: every
	/// canonical reference names exactly one universe.
	/// </summary>
	public readonly struct UniverseEntityRef : IEquatable<UniverseEntityRef>
	{
		/// <summary>Canonical slot id. Non-negative for valid references.</summary>
		public readonly long Id;

		/// <summary>
		/// Lifetime counter for the slot. Advanced whenever the slot is
		/// recycled after retirement, so stale references fail validation.
		/// </summary>
		public readonly int Generation;

		/// <summary>
		/// The issuing universe. Positive for valid references; references
		/// from another universe never resolve in this universe.
		/// </summary>
		public readonly int UniverseId;

		public UniverseEntityRef(long id, int generation, int universeId)
		{
			Id = id;
			Generation = generation;
			UniverseId = universeId;
		}

		/// <summary>
		/// True when the reference carries a non-negative slot id and a
		/// positive universe id.
		/// </summary>
		public bool IsValid => Id >= 0 && UniverseId > 0;

		public static readonly UniverseEntityRef None =
			new UniverseEntityRef(-1, 0, 0);

		public bool Equals(UniverseEntityRef other)
		{
			return Id == other.Id
				&& Generation == other.Generation
				&& UniverseId == other.UniverseId;
		}

		public override bool Equals(object obj)
		{
			return obj is UniverseEntityRef other && Equals(other);
		}

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = (int)(Id ^ (Id >> 32));
				hash = (hash * 397) ^ Generation;
				hash = (hash * 397) ^ UniverseId;
				return hash;
			}
		}

		public static bool operator ==(UniverseEntityRef left, UniverseEntityRef right) => left.Equals(right);

		public static bool operator !=(UniverseEntityRef left, UniverseEntityRef right) => !left.Equals(right);

		public override string ToString()
		{
			return IsValid
				? $"UniverseEntity({Id}:{Generation}@U{UniverseId})"
				: "UniverseEntity(None)";
		}
	}
}