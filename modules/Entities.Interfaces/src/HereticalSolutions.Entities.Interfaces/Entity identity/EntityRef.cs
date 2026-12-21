using System;

namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Canonical entity identity across all backends and worlds.
	/// <see cref="Id"/> identifies the slot (backend-assigned or pre-allocated),
	/// <see cref="Generation"/> distinguishes lifetimes of a recycled slot (ABA-safe),
	/// <see cref="WorldId"/> identifies the authoritative home world (-1 = world-agnostic).
	/// Boundary representations (network entity ids, persistence keys, opt-in Guid
	/// identifiers) are translated at the edges, not here.
	/// </summary>
	public readonly struct EntityRef : IEquatable<EntityRef>
	{
		/// <summary>Backend-assigned or pre-allocated slot identity. -1 = invalid.</summary>
		public readonly long Id;

		/// <summary>Staleness guard: incremented every time a slot is recycled.</summary>
		public readonly int Generation;

		/// <summary>Authoritative home world. -1 = world-agnostic.</summary>
		public readonly int WorldId;

		public EntityRef(long id, int generation, int worldId = -1)
		{
			Id = id;
			Generation = generation;
			WorldId = worldId;
		}

		public bool IsValid => Id >= 0;

		public static readonly EntityRef None = new EntityRef(-1, 0, -1);

		public bool Equals(EntityRef other)
		{
			return Id == other.Id
				&& Generation == other.Generation
				&& WorldId == other.WorldId;
		}

		public override bool Equals(object obj)
		{
			return obj is EntityRef other && Equals(other);
		}

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = Id.GetHashCode();
				hash = (hash * 397) ^ Generation;
				hash = (hash * 397) ^ WorldId;
				return hash;
			}
		}

		public static bool operator ==(EntityRef left, EntityRef right) => left.Equals(right);

		public static bool operator !=(EntityRef left, EntityRef right) => !left.Equals(right);

		public override string ToString()
		{
			return IsValid
				? $"Entity({Id}:{Generation}@W{WorldId})"
				: "Entity(None)";
		}
	}
}
