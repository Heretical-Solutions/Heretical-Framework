using System;

using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// One directed universe relation edge: the source canonical entity, the
	/// relation key, and the target canonical entity.
	///
	/// Relation endpoints live exclusively in the canonical identity space —
	/// the full generation-safe <see cref="UniverseEntityRef"/> (slot id,
	/// generation, and issuing universe) — separate from domain entity and
	/// backend-native identities. An edge therefore never aliases a recycled
	/// slot (the generation distinguishes lifetimes), a foreign-universe
	/// reference never matches, and an edge is meaningful across domain
	/// boundaries: endpoints resolve per domain through the universe's
	/// cross-domain resolver rather than through any domain-local storage.
	/// </summary>
	public readonly struct UniverseRelationEdge : IEquatable<UniverseRelationEdge>
	{
		/// <summary>The source canonical entity.</summary>
		public readonly UniverseEntityRef Source;

		/// <summary>The relation key naming the edge on the source.</summary>
		public readonly string Key;

		/// <summary>The target canonical entity.</summary>
		public readonly UniverseEntityRef Target;

		public UniverseRelationEdge(
			UniverseEntityRef source,
			string key,
			UniverseEntityRef target)
		{
			Source = source;
			Key = key;
			Target = target;
		}

		public bool Equals(UniverseRelationEdge other)
		{
			return Source == other.Source
				&& string.Equals(Key, other.Key, StringComparison.Ordinal)
				&& Target == other.Target;
		}

		public override bool Equals(object obj)
		{
			return obj is UniverseRelationEdge other && Equals(other);
		}

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = Source.GetHashCode();
				hash = (hash * 397) ^ (Key?.GetHashCode() ?? 0);
				hash = (hash * 397) ^ Target.GetHashCode();
				return hash;
			}
		}

		public static bool operator ==(UniverseRelationEdge left, UniverseRelationEdge right) => left.Equals(right);

		public static bool operator !=(UniverseRelationEdge left, UniverseRelationEdge right) => !left.Equals(right);

		public override string ToString()
		{
			return $"{Source} -[{Key}]-> {Target}";
		}
	}
}