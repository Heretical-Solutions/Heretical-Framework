using System;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// Generation-safe network identity of a replicated network object: the
	/// replication library's entity slot identity plus the version distinguishing
	/// lifetimes of a recycled slot. Callbacks that carry only a stale or recycled
	/// identity fail to resolve against this key, so recycled identities cannot
	/// contaminate freshly constructed entities.
	/// </summary>
	public readonly struct LesNetworkEntityKey : IEquatable<LesNetworkEntityKey>
	{
		/// <summary>Slot identity reserved as invalid; the replication library never assigns it.</summary>
		public const ushort InvalidEntityId = 0;

		/// <summary>The replication library's entity slot identity.</summary>
		public readonly ushort EntityId;

		/// <summary>Slot lifetime version; incremented whenever the slot is recycled.</summary>
		public readonly byte Version;

		/// <summary>Creates a network entity key.</summary>
		/// <param name="entityId">The replication library's entity slot identity.</param>
		/// <param name="version">The slot lifetime version.</param>
		public LesNetworkEntityKey(ushort entityId, byte version)
		{
			EntityId = entityId;
			Version = version;
		}

		/// <summary>Whether the key addresses a valid network entity slot.</summary>
		public bool IsValid => EntityId != InvalidEntityId;

		/// <summary>The invalid key.</summary>
		public static readonly LesNetworkEntityKey None =
			new LesNetworkEntityKey(InvalidEntityId, 0);

		/// <summary>Value equality over the full identity (slot and version).</summary>
		public bool Equals(LesNetworkEntityKey other)
			=> EntityId == other.EntityId && Version == other.Version;

		/// <inheritdoc/>
		public override bool Equals(object obj)
			=> obj is LesNetworkEntityKey other && Equals(other);

		/// <inheritdoc/>
		public override int GetHashCode()
			=> unchecked((EntityId.GetHashCode() * 397) ^ Version);

		/// <summary>Equality operator.</summary>
		public static bool operator ==(LesNetworkEntityKey left, LesNetworkEntityKey right)
			=> left.Equals(right);

		/// <summary>Inequality operator.</summary>
		public static bool operator !=(LesNetworkEntityKey left, LesNetworkEntityKey right)
			=> !left.Equals(right);

		/// <summary>Readable identity representation.</summary>
		public override string ToString()
			=> IsValid ? $"LesNet({EntityId}:v{Version})" : "LesNet(None)";
	}
}