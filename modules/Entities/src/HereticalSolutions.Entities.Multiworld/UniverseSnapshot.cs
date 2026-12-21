using System;
using System.Collections.Generic;

using HereticalSolutions.Entities.Snapshots;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// One captured canonical slot generation: the slot id and its generation
	/// counter at capture time. Captured allocator state records the generation
	/// of every canonical slot ever issued, so a restore can retire and recycle
	/// slots exactly as they were and stale references keep failing
	/// generation validation after the restore.
	/// </summary>
	public struct UniverseSlotGeneration
	{
		/// <summary>The canonical slot id.</summary>
		public long Id;

		/// <summary>The slot's generation counter at capture time.</summary>
		public int Generation;
	}

	/// <summary>
	/// One captured component-ownership registration: the mutable component
	/// type and its one owning domain (one owning domain per mutable component
	/// type).
	/// </summary>
	public struct UniverseOwnershipEntry
	{
		/// <summary>The mutable component type.</summary>
		public Type ComponentType;

		/// <summary>The domain owning the type.</summary>
		public int DomainId;
	}

	/// <summary>
	/// One captured projected-component registration: a component type
	/// projected one-way from its owning source domain into a target domain.
	/// The target domain can never become the type's owning domain, so a
	/// projection copy is never an authoritative mutable component.
	/// </summary>
	public struct UniverseProjectionEntry
	{
		/// <summary>The projected component type.</summary>
		public Type ComponentType;

		/// <summary>The source (owning) domain.</summary>
		public int SourceDomainId;

		/// <summary>The projection target domain.</summary>
		public int TargetDomainId;
	}

	/// <summary>
	/// One captured queued-attach idempotency ledger entry: the canonical
	/// entity, the domain, and the operation id of a successful queued attach
	/// whose membership was still live at capture.
	/// </summary>
	public struct UniverseAttachLedgerEntry
	{
		/// <summary>The canonical entity of the recorded attach.</summary>
		public UniverseEntityRef Entity;

		/// <summary>The attached domain.</summary>
		public int DomainId;

		/// <summary>The idempotent attach operation id.</summary>
		public long OperationId;
	}

	/// <summary>
	/// One captured domain of a universe snapshot: the domain id and the
	/// domain's own world snapshot captured through the domain's per-domain
	/// snapshot ring at the same tick. The per-domain world snapshot follows
	/// the single-manager snapshot contract (declared coverage, copy policy,
	/// and reconcile semantics) composed unchanged at universe level.
	/// </summary>
	public struct UniverseDomainSnapshot
	{
		/// <summary>The captured domain id.</summary>
		public int DomainId;

		/// <summary>The domain's captured world snapshot.</summary>
		public WorldSnapshot World;
	}

	/// <summary>
	/// A captured universe snapshot at one tick: the complete declared
	/// universe state a deterministic resume requires, captured behind the
	/// universe capture barrier. Declared coverage:
	///
	/// - The canonical allocator state: the next canonical id, the generation
	///   of every canonical slot ever issued, and the free-slot stack (top
	///   first), so slot retirement and recycling restore exactly.
	/// - The canonical entity registry and membership mappings: every
	///   <see cref="CanonicalEntitySnapshot"/> (reference, retained scope,
	///   primary domain, and every membership record with its full domain
	///   reference, lifecycle state, and operation token).
	/// - The membership operation token counter, so a stale or newer delayed
	///   completion is rejected exactly as before the capture.
	/// - The queued-attach idempotency ledger, so redelivery of a recorded
	///   attach operation keeps its idempotent semantics.
	/// - The universe relations: every directed relation edge (source
	///   canonical entity, key, and target canonical entity), so the declared
	///   relation state restores exactly — including keep-stale edges whose
	///   endpoint was despawned or natively destroyed before the capture
	///   (they restore verbatim and fail resolution honestly against the
	///   restored state).
	/// - The component-ownership registry and the projected-component
	///   definitions.
	/// - The registered bridge-projection source domains (the bridge
	///   instances themselves are caller-owned live objects; see the store
	///   contract for the restore policy).
	/// - Every participating domain's entity state, composed through the
	///   domain's per-domain <see cref="WorldSnapshot"/> at the same tick
	///   (projections included, under the single-manager copy policy).
	///
	/// Outside the snapshot contract (documented exclusions, inherited from
	/// the single-manager contract and the universe design): RNG state,
	/// system-internal state, event queues, network state (no network
	/// participation exists yet), view bindings, prototype links, stasis
	/// membership, and bridge projection mappings (a restore leaves mappings
	/// for the next bridge sync to reconcile).
	///
	/// The arrays are sorted for deterministic capture and comparison:
	/// canonical entities by (slot id, generation), memberships by domain id,
	/// domains by domain id, ownership/projection entries by type name,
	/// ledger entries by (entity, domain), and relation edges by (source,
	/// key).
	/// </summary>
	public sealed class UniverseSnapshot
	{
		/// <summary>The captured schema version of every snapshot.</summary>
		public int SchemaVersion;

		/// <summary>The tick this snapshot represents (end-of-tick state).</summary>
		public uint Tick;

		/// <summary>The issuing universe id.</summary>
		public int UniverseId;

		/// <summary>Canonical entity records, sorted by (slot id, generation).</summary>
		public CanonicalEntitySnapshot[] CanonicalEntities;

		/// <summary>The next canonical id at capture time.</summary>
		public long NextCanonicalId;

		/// <summary>The generation of every canonical slot ever issued, sorted by slot id.</summary>
		public UniverseSlotGeneration[] CanonicalGenerations;

		/// <summary>The free canonical slots at capture time, top of stack first.</summary>
		public long[] CanonicalFreeSlots;

		/// <summary>The membership operation token counter at capture time.</summary>
		public long NextMembershipToken;

		/// <summary>The component-ownership registrations, sorted by type name.</summary>
		public UniverseOwnershipEntry[] ComponentOwnerships;

		/// <summary>The projected-component definitions, sorted by type name.</summary>
		public UniverseProjectionEntry[] ProjectedComponents;

		/// <summary>The source domains of the registered bridge projections, sorted.</summary>
		public int[] RegisteredBridgeSourceDomains;

		/// <summary>The queued-attach ledger entries, sorted by (entity, domain).</summary>
		public UniverseAttachLedgerEntry[] AttachLedger;

		/// <summary>
		/// The captured universe relations: every directed relation edge,
		/// sorted by (source id, source generation, key). The mirrored
		/// received indexes are derived state, reconstructed from the edge
		/// set at restore.
		/// </summary>
		public UniverseRelationEdge[] Relations;

		/// <summary>The captured domains and their world snapshots, sorted by domain id.</summary>
		public UniverseDomainSnapshot[] Domains;

		/// <summary>
		/// Structural equality against another snapshot: the complete declared
		/// state — universe id, canonical records with every membership
		/// (reference, scope, primary domain, state, and token), the allocator
		/// and token-counter state, the ownership registry, the projection
		/// definitions, the attach ledger, the relation edges, the
		/// bridge-projection source domains, and every domain's world snapshot
		/// under the supplied component comparer (the single-manager
		/// structural equality). The tick and schema version are capture
		/// metadata and are not part of the structural comparison, mirroring
		/// the single-manager contract. Used by rollback/replay determinism
		/// checks to compare complete declared state.
		/// </summary>
		public bool StateEquals(UniverseSnapshot other, IEqualityComparer<object> componentComparer = null)
		{
			if (other == null) return false;
			if (UniverseId != other.UniverseId) return false;

			int canonicalA = CanonicalEntities?.Length ?? 0;
			int canonicalB = other.CanonicalEntities?.Length ?? 0;
			if (canonicalA != canonicalB) return false;

			for (int i = 0; i < canonicalA; i++)
			{
				ref var a = ref CanonicalEntities[i];
				ref var b = ref other.CanonicalEntities[i];

				if (a.Entity != b.Entity) return false;
				if (a.Scope != b.Scope) return false;
				if (a.PrimaryDomainId != b.PrimaryDomainId) return false;
				if (a.Memberships.Length != b.Memberships.Length) return false;

				for (int j = 0; j < a.Memberships.Length; j++)
					if (a.Memberships[j] != b.Memberships[j])
						return false;
			}

			if (NextCanonicalId != other.NextCanonicalId) return false;
			if (NextMembershipToken != other.NextMembershipToken) return false;

			int gensA = CanonicalGenerations?.Length ?? 0;
			int gensB = other.CanonicalGenerations?.Length ?? 0;
			if (gensA != gensB) return false;

			for (int i = 0; i < gensA; i++)
			{
				if (CanonicalGenerations[i].Id != other.CanonicalGenerations[i].Id) return false;
				if (CanonicalGenerations[i].Generation != other.CanonicalGenerations[i].Generation) return false;
			}

			int freeA = CanonicalFreeSlots?.Length ?? 0;
			int freeB = other.CanonicalFreeSlots?.Length ?? 0;
			if (freeA != freeB) return false;

			for (int i = 0; i < freeA; i++)
				if (CanonicalFreeSlots[i] != other.CanonicalFreeSlots[i])
					return false;

			if (!EntriesEqual(ComponentOwnerships, other.ComponentOwnerships)) return false;
			if (!ProjectedEqual(ProjectedComponents, other.ProjectedComponents)) return false;
			if (!LedgerEqual(AttachLedger, other.AttachLedger)) return false;
			if (!RelationsEqual(Relations, other.Relations)) return false;

			int bridgesA = RegisteredBridgeSourceDomains?.Length ?? 0;
			int bridgesB = other.RegisteredBridgeSourceDomains?.Length ?? 0;
			if (bridgesA != bridgesB) return false;

			for (int i = 0; i < bridgesA; i++)
				if (RegisteredBridgeSourceDomains[i] != other.RegisteredBridgeSourceDomains[i])
					return false;

			int domainsA = Domains?.Length ?? 0;
			int domainsB = other.Domains?.Length ?? 0;
			if (domainsA != domainsB) return false;

			for (int i = 0; i < domainsA; i++)
			{
				if (Domains[i].DomainId != other.Domains[i].DomainId) return false;

				if (!Domains[i].World.StateEquals(other.Domains[i].World, componentComparer))
					return false;
			}

			return true;
		}

		private static bool EntriesEqual(UniverseOwnershipEntry[] left, UniverseOwnershipEntry[] right)
		{
			int countA = left?.Length ?? 0;
			int countB = right?.Length ?? 0;
			if (countA != countB) return false;

			for (int i = 0; i < countA; i++)
			{
				if (left[i].ComponentType != right[i].ComponentType) return false;
				if (left[i].DomainId != right[i].DomainId) return false;
			}

			return true;
		}

		private static bool ProjectedEqual(UniverseProjectionEntry[] left, UniverseProjectionEntry[] right)
		{
			int countA = left?.Length ?? 0;
			int countB = right?.Length ?? 0;
			if (countA != countB) return false;

			for (int i = 0; i < countA; i++)
			{
				if (left[i].ComponentType != right[i].ComponentType) return false;
				if (left[i].SourceDomainId != right[i].SourceDomainId) return false;
				if (left[i].TargetDomainId != right[i].TargetDomainId) return false;
			}

			return true;
		}

		private static bool LedgerEqual(UniverseAttachLedgerEntry[] left, UniverseAttachLedgerEntry[] right)
		{
			int countA = left?.Length ?? 0;
			int countB = right?.Length ?? 0;
			if (countA != countB) return false;

			for (int i = 0; i < countA; i++)
			{
				if (left[i].Entity != right[i].Entity) return false;
				if (left[i].DomainId != right[i].DomainId) return false;
				if (left[i].OperationId != right[i].OperationId) return false;
			}

			return true;
		}

		private static bool RelationsEqual(UniverseRelationEdge[] left, UniverseRelationEdge[] right)
		{
			int countA = left?.Length ?? 0;
			int countB = right?.Length ?? 0;
			if (countA != countB) return false;

			for (int i = 0; i < countA; i++)
				if (left[i] != right[i]) return false;

			return true;
		}
	}
}