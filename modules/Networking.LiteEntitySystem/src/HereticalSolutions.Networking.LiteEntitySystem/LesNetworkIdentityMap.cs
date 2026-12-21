using System;
using System.Collections.Generic;
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// Adapter-owned, session-scoped mapping between replication-library network
	/// identities and framework identities. One map instance is scoped to one
	/// connection session epoch; every registration carries the full generation-safe
	/// triple (canonical reference, domain reference, network entity key), and every
	/// resolution validates the full key, so callbacks carrying stale or recycled
	/// identities fail to resolve and cannot contaminate fresh entities. Duplicate
	/// registrations of a key, a canonical reference, or a domain reference are
	/// rejected; removal is a tombstone that must happen before destruction callbacks
	/// can observe a recycled identity.
	/// </summary>
	public sealed class LesNetworkIdentityMap
	{
		private readonly Dictionary<LesNetworkEntityKey, LesNetworkIdentity> byKey =
			new Dictionary<LesNetworkEntityKey, LesNetworkIdentity>();

		private readonly Dictionary<UniverseEntityRef, LesNetworkEntityKey> byCanonical =
			new Dictionary<UniverseEntityRef, LesNetworkEntityKey>();

		private readonly Dictionary<EntityRef, LesNetworkIdentity> byDomainRef =
			new Dictionary<EntityRef, LesNetworkIdentity>();

		/// <summary>
		/// Creates an identity map scoped to a connection session epoch.
		/// </summary>
		/// <param name="sessionEpoch">
		/// The positive epoch identifying the connection session the map is scoped to.
		/// </param>
		/// <exception cref="ArgumentOutOfRangeException">
		/// The epoch is not positive.
		/// </exception>
		public LesNetworkIdentityMap(long sessionEpoch)
		{
			if (sessionEpoch <= 0)
				throw new ArgumentOutOfRangeException(nameof(sessionEpoch));

			SessionEpoch = sessionEpoch;
		}

		/// <summary>The connection session epoch this map is scoped to.</summary>
		public long SessionEpoch { get; }

		/// <summary>The number of live bindings.</summary>
		public int Count => byKey.Count;

		/// <summary>
		/// Registers a binding. Fails when any part of the identity is invalid, when
		/// the network key, the canonical reference, or the domain reference is already
		/// registered (duplicate bindings are rejected, not overwritten).
		/// </summary>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <param name="domainRef">The domain entity reference.</param>
		/// <param name="key">The network entity key.</param>
		/// <returns>Whether the registration succeeded.</returns>
		public bool TryRegister(
			UniverseEntityRef canonical,
			EntityRef domainRef,
			LesNetworkEntityKey key)
		{
			if (!canonical.IsValid || !domainRef.IsValid || !key.IsValid)
				return false;

			if (byKey.ContainsKey(key) || byCanonical.ContainsKey(canonical) || byDomainRef.ContainsKey(domainRef))
				return false;

			var identity = new LesNetworkIdentity(canonical, domainRef);
			byKey[key] = identity;
			byCanonical[canonical] = key;
			byDomainRef[domainRef] = identity;
			return true;
		}

		/// <summary>
		/// Resolves the identity bound to a network entity key. The full key
		/// (slot and version) must match; a stale version fails to resolve.
		/// </summary>
		/// <param name="key">The network entity key.</param>
		/// <param name="identity">The bound identity when resolution succeeds.</param>
		/// <returns>Whether the key resolves to a live binding.</returns>
		public bool TryResolve(LesNetworkEntityKey key, out LesNetworkIdentity identity)
			=> byKey.TryGetValue(key, out identity);

		/// <summary>
		/// Resolves the canonical reference bound to a network entity key.
		/// </summary>
		/// <param name="key">The network entity key.</param>
		/// <param name="canonical">The bound canonical reference when resolution succeeds.</param>
		/// <returns>Whether the key resolves to a live binding.</returns>
		public bool TryResolveCanonical(LesNetworkEntityKey key, out UniverseEntityRef canonical)
		{
			if (byKey.TryGetValue(key, out var identity))
			{
				canonical = identity.Canonical;
				return true;
			}

			canonical = default;
			return false;
		}

		/// <summary>
		/// Resolves the network key bound to a canonical reference (the publication
		/// direction: authoritative entity to network object).
		/// </summary>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <param name="key">The bound network key when resolution succeeds.</param>
		/// <returns>Whether the canonical reference resolves to a live binding.</returns>
		public bool TryGetKey(UniverseEntityRef canonical, out LesNetworkEntityKey key)
			=> byCanonical.TryGetValue(canonical, out key);

		/// <summary>
		/// Resolves the identity bound to a domain entity reference (the change-record
		/// routing direction: domain entity to network object).
		/// </summary>
		/// <param name="domainRef">The domain entity reference.</param>
		/// <param name="identity">The bound identity when resolution succeeds.</param>
		/// <returns>Whether the domain reference resolves to a live binding.</returns>
		public bool TryResolveByDomainRef(EntityRef domainRef, out LesNetworkIdentity identity)
			=> byDomainRef.TryGetValue(domainRef, out identity);

		/// <summary>
		/// Removes the binding for a network entity key (tombstone). Must happen
		/// before destruction callbacks can observe a recycled identity, so callbacks
		/// for the removed generation fail to resolve.
		/// </summary>
		/// <param name="key">The network entity key.</param>
		/// <returns>Whether a binding was removed.</returns>
		public bool TryRemove(LesNetworkEntityKey key)
		{
			if (!byKey.TryGetValue(key, out var identity))
				return false;

			byKey.Remove(key);
			byCanonical.Remove(identity.Canonical);
			byDomainRef.Remove(identity.DomainRef);
			return true;
		}

		/// <summary>Removes every binding from the map.</summary>
		public void Clear()
		{
			byKey.Clear();
			byCanonical.Clear();
			byDomainRef.Clear();
		}
	}
}