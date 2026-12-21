using System;

namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Stable prototype identity: human-readable string id plus its deterministic
	/// FNV-1a 32-bit hash (network-stable across sessions/peers, precomputed once
	/// instead of re-hashed ad hoc at call sites).
	/// </summary>
	public readonly struct PrototypeRef : IEquatable<PrototypeRef>
	{
		public readonly string Id;

		public readonly int Hash;

		public PrototypeRef(string id)
		{
			Id = id;
			Hash = id != null
				? StableStringHash.Compute(id)
				: 0;
		}

		private PrototypeRef(string id, int hash)
		{
			Id = id;
			Hash = hash;
		}

		/// <summary>
		/// Hash-only ref for network/lookup paths where only the stable hash is
		/// known. Repositories resolve these through their hash index.
		/// </summary>
		public static PrototypeRef FromHash(int hash) => new PrototypeRef(null, hash);

		public bool IsValid => Id != null || Hash != 0;

		public static readonly PrototypeRef None = new PrototypeRef(null);

		public bool Equals(PrototypeRef other)
		{
			return Hash == other.Hash && Id == other.Id;
		}

		public override bool Equals(object obj)
		{
			return obj is PrototypeRef other && Equals(other);
		}

		public override int GetHashCode() => Hash;

		public static bool operator ==(PrototypeRef left, PrototypeRef right) => left.Equals(right);

		public static bool operator !=(PrototypeRef left, PrototypeRef right) => !left.Equals(right);

		public override string ToString() => IsValid ? $"Prototype({Id})" : "Prototype(None)";
	}

	/// <summary>
	/// Deterministic FNV-1a 32-bit string hash so prototype ids are stable
	/// across sessions and peers.
	/// </summary>
	public static class StableStringHash
	{
		private const uint OFFSET_BASIS = 2166136261u;

		private const uint PRIME = 16777619u;

		public static int Compute(string value)
		{
			unchecked
			{
				uint hash = OFFSET_BASIS;

				for (int i = 0; i < value.Length; i++)
				{
					hash ^= value[i];
					hash *= PRIME;
				}

				return (int)hash;
			}
		}
	}
}
