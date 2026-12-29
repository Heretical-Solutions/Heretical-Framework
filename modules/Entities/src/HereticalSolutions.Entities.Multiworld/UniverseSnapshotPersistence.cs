using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Snapshots;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// The versioned persisted representation of a complete declared universe
	/// snapshot: the serialized form of the in-memory snapshot record, carrying
	/// every declared value as primitives, sorted arrays, and component type
	/// names resolved by the consumer at load. The envelope is explicitly
	/// versioned (<see cref="SchemaVersion"/> continues the snapshot schema
	/// version lineage): a record carrying any other version is rejected before
	/// any state is written.
	/// <para>
	/// Declared coverage — the complete declared universe state: the universe
	/// id, tick, and schema version; the canonical allocator state (the next
	/// canonical id, the generation of every canonical slot ever issued, and
	/// the free-slot stack); the canonical entity registry and memberships
	/// (reference, retained scope, primary domain, domain references, lifecycle
	/// states, and operation tokens); the membership operation token counter;
	/// the component-ownership registry and the projected-component
	/// definitions; the registered bridge-projection source domains; the
	/// queued-attach idempotency ledger; the universe relation edges (source
	/// canonical reference, key, and target canonical reference); and every
	/// domain's world snapshot (entities, components under the domains'
	/// declared copy policies, and declared capture exclusions); and the
	/// flyweight sections — every participating intrinsic registry's component
	/// catalog, record identities with pinned content hashes, the versioned
	/// encoded component-value payloads, and the registry allocator state, plus
	/// every domain's flyweight binding declarations.
	/// </para>
	/// <para>
	/// Outside the persisted contract — the same exclusions as the snapshot
	/// contract: RNG state, system-internal state, event queues, network state,
	/// view bindings, prototype links, stasis membership, and bridge projection
	/// mappings are NOT persisted. Operational registry state (live reference
	/// counts, outstanding leases, table row indices) is NOT persisted either:
	/// a restore invalidates every pre-restore lease, and bindings plus
	/// snapshot retention re-acquire their leases afterward.
	/// </para>
	/// </summary>
	public sealed class UniverseSnapshotRecord
	{
		/// <summary>The snapshot schema version this record is written under.</summary>
		public int SchemaVersion;

		/// <summary>The tick the captured state belongs to.</summary>
		public uint Tick;

		/// <summary>The universe id the captured state belongs to.</summary>
		public int UniverseId;

		/// <summary>The next canonical id the allocator would hand out.</summary>
		public long NextCanonicalId;

		/// <summary>The membership operation token counter at capture time.</summary>
		public long NextMembershipToken;

		/// <summary>The canonical entity registry and memberships.</summary>
		public PersistedCanonicalEntity[] CanonicalEntities;

		/// <summary>The generation of every canonical slot ever issued.</summary>
		public PersistedSlotGeneration[] CanonicalGenerations;

		/// <summary>The canonical free-slot stack (LIFO; the top is the last entry).</summary>
		public long[] CanonicalFreeSlots;

		/// <summary>The component-ownership registry.</summary>
		public PersistedComponentOwnership[] ComponentOwnerships;

		/// <summary>The projected-component definitions.</summary>
		public PersistedProjectedComponent[] ProjectedComponents;

		/// <summary>The registered bridge-projection source domains, ascending.</summary>
		public int[] RegisteredBridgeSourceDomains;

		/// <summary>The queued-attach idempotency ledger.</summary>
		public PersistedAttachLedgerEntry[] AttachLedger;

		/// <summary>
		/// The universe relation edges: every directed edge (source canonical
		/// reference, key, and target canonical reference), sorted by
		/// (source, key).
		/// </summary>
		public PersistedRelationEdge[] Relations;

		/// <summary>Every registered domain's captured world snapshot.</summary>
		public PersistedUniverseDomain[] Domains;

		/// <summary>
		/// The flyweight registry snapshots (component catalog, every published
		/// record's identity and pinned content hash, the versioned encoded
		/// component-value payloads, and the registry allocator state), sorted
		/// by registry epoch.
		/// </summary>
		public PersistedIntrinsicRegistry[] FlyweightRegistries;

		/// <summary>
		/// The flyweight binding declarations per domain (exact record
		/// references, binding versions, and suppression state), sorted by
		/// domain id.
		/// </summary>
		public PersistedIntrinsicDomainBinding[] FlyweightBindings;
	}

	/// <summary>
	/// One persisted canonical entity: its reference, retained scope, primary
	/// domain, and its domain memberships with their captured lifecycle states
	/// and operation tokens.
	/// </summary>
	public struct PersistedCanonicalEntity
	{
		/// <summary>The canonical slot id.</summary>
		public long Id;

		/// <summary>The canonical generation counter.</summary>
		public int Generation;

		/// <summary>The universe the reference belongs to.</summary>
		public int UniverseId;

		/// <summary>The retained scope (world routing policy).</summary>
		public EEntityScope Scope;

		/// <summary>The primary (owning) domain id.</summary>
		public int PrimaryDomainId;

		/// <summary>The domain memberships, ascending by domain id.</summary>
		public PersistedDomainMembership[] Memberships;
	}

	/// <summary>
	/// One persisted domain membership: the canonical reference, the domain, the
	/// full domain entity reference, the lifecycle state, and the operation
	/// token.
	/// </summary>
	public struct PersistedDomainMembership
	{
		/// <summary>The canonical slot id.</summary>
		public long EntityId;

		/// <summary>The canonical generation counter.</summary>
		public int EntityGeneration;

		/// <summary>The universe the canonical reference belongs to.</summary>
		public int EntityUniverseId;

		/// <summary>The domain id.</summary>
		public int DomainId;

		/// <summary>The domain entity slot id.</summary>
		public long DomainRefId;

		/// <summary>The domain entity generation counter.</summary>
		public int DomainRefGeneration;

		/// <summary>The domain entity world id.</summary>
		public int DomainRefWorldId;

		/// <summary>The membership lifecycle state.</summary>
		public EDomainMembershipState State;

		/// <summary>The operation token of the deferred completion.</summary>
		public long OperationToken;
	}

	/// <summary>
	/// One persisted canonical slot generation: the slot id and its generation
	/// counter at capture time.
	/// </summary>
	public struct PersistedSlotGeneration
	{
		/// <summary>The canonical slot id.</summary>
		public long Id;

		/// <summary>The generation counter issued for the slot.</summary>
		public int Generation;
	}

	/// <summary>
	/// One persisted component ownership: the component type name (resolved by
	/// the consumer's resolver at load) and the owning domain id.
	/// </summary>
	public struct PersistedComponentOwnership
	{
		/// <summary>The component type's full name (or type name when the full
		/// name is unavailable).</summary>
		public string ComponentType;

		/// <summary>The owning domain id.</summary>
		public int DomainId;
	}

	/// <summary>
	/// One persisted projected-component definition: the component type name
	/// and the source and target domain ids.
	/// </summary>
	public struct PersistedProjectedComponent
	{
		/// <summary>The component type's full name (or type name when the full
		/// name is unavailable).</summary>
		public string ComponentType;

		/// <summary>The source (authoritative) domain id.</summary>
		public int SourceDomainId;

		/// <summary>The target (projected) domain id.</summary>
		public int TargetDomainId;
	}

	/// <summary>
	/// One persisted queued-attach idempotency ledger entry: the canonical
	/// reference, the domain, and the attach operation id.
	/// </summary>
	public struct PersistedAttachLedgerEntry
	{
		/// <summary>The canonical slot id.</summary>
		public long EntityId;

		/// <summary>The canonical generation counter.</summary>
		public int EntityGeneration;

		/// <summary>The universe the canonical reference belongs to.</summary>
		public int EntityUniverseId;

		/// <summary>The domain id.</summary>
		public int DomainId;

		/// <summary>The attach operation id.</summary>
		public long OperationId;
	}

	/// <summary>
	/// One persisted universe relation edge: the source and target canonical
	/// references (slot id, generation, and issuing universe) and the
	/// relation key. The mirrored received indexes are derived state and are
	/// reconstructed from the edge set at restore.
	/// </summary>
	public struct PersistedRelationEdge
	{
		/// <summary>The source canonical slot id.</summary>
		public long SourceId;

		/// <summary>The source canonical generation counter.</summary>
		public int SourceGeneration;

		/// <summary>The universe the source reference belongs to.</summary>
		public int SourceUniverseId;

		/// <summary>The relation key.</summary>
		public string Key;

		/// <summary>The target canonical slot id.</summary>
		public long TargetId;

		/// <summary>The target canonical generation counter.</summary>
		public int TargetGeneration;

		/// <summary>The universe the target reference belongs to.</summary>
		public int TargetUniverseId;
	}

	/// <summary>
	/// One persisted domain snapshot: the domain id and its captured world
	/// record.
	/// </summary>
	public sealed class PersistedUniverseDomain
	{
		/// <summary>The domain id.</summary>
		public int DomainId;

		/// <summary>The captured world snapshot of the domain.</summary>
		public PersistedWorld World;
	}

	/// <summary>
	/// One persisted world snapshot: the tick, the world id, the captured
	/// entities with their components, and the declared capture exclusions.
	/// </summary>
	public sealed class PersistedWorld
	{
		/// <summary>The tick the world state belongs to.</summary>
		public uint Tick;

		/// <summary>The world id.</summary>
		public int WorldId;

		/// <summary>The captured entities, ordered by reference id.</summary>
		public PersistedEntity[] Entities;

		/// <summary>The declared capture exclusions, ascending by reference id.</summary>
		public PersistedEntityRef[] ExcludedEntityRefs;
	}

	/// <summary>
	/// One persisted captured entity: its domain reference, its ownership, and
	/// its captured components.
	/// </summary>
	public struct PersistedEntity
	{
		/// <summary>The domain entity reference.</summary>
		public PersistedEntityRef Ref;

		/// <summary>The entity ownership.</summary>
		public EEntityOwnership Ownership;

		/// <summary>The captured components, ordered by type name.</summary>
		public PersistedComponent[] Components;
	}

	/// <summary>
	/// One persisted entity reference: the slot id, the generation counter, and
	/// the world id.
	/// </summary>
	public struct PersistedEntityRef
	{
		/// <summary>The entity slot id.</summary>
		public long Id;

		/// <summary>The generation counter.</summary>
		public int Generation;

		/// <summary>The world id.</summary>
		public int WorldId;
	}

	/// <summary>
	/// One persisted captured component: the component type name (resolved by
	/// the consumer's resolver at load) and the serialized captured value — the
	/// JSON text of the value produced under the domain's declared copy policy
	/// at capture time, or null when the captured value was null. Persistence
	/// serializes the captured record; it does not re-derive values or re-apply
	/// capture policies.
	/// </summary>
	public struct PersistedComponent
	{
		/// <summary>The component type's full name (or type name when the full
		/// name is unavailable).</summary>
		public string Type;

		/// <summary>The serialized captured value, or null.</summary>
		public string Value;
	}

	/// <summary>
	/// One persisted component registration of a flyweight registry snapshot:
	/// the component schema id, the component type name, the registration
	/// ordinal, the owning component-ownership domain, and whether a
	/// deep-freeze/canonicalization payload policy was registered.
	/// </summary>
	public struct PersistedIntrinsicComponentRegistration
	{
		/// <summary>The component schema id (1-based; 0 is reserved).</summary>
		public uint ComponentId;

		/// <summary>The component type's full name (or type name when the full
		/// name is unavailable).</summary>
		public string ComponentType;

		/// <summary>The registration ordinal at capture time.</summary>
		public int Ordinal;

		/// <summary>The owning component-ownership domain.</summary>
		public string OwningDomain;

		/// <summary>Whether a deep-freeze/canonicalization policy was registered.</summary>
		public bool HasPayloadPolicy;
	}

	/// <summary>
	/// One persisted published record of a flyweight registry snapshot: the
	/// slot and generation of its registry handle, its exact definition identity
	/// and revision, its component schema ids (sorted ascending), its pinned
	/// content hash, and its owning component-ownership domain. The component
	/// values themselves live in the registry's versioned encoded payload
	/// (opaque to this envelope) and are decoded through the target registry's
	/// own component registrations at load.
	/// </summary>
	public struct PersistedIntrinsicRecord
	{
		/// <summary>The registry slot holding the record.</summary>
		public int Slot;

		/// <summary>The slot's generation at capture time.</summary>
		public uint Generation;

		/// <summary>The record's intrinsic definition identity value.</summary>
		public string DefinitionId;

		/// <summary>The record's revision.</summary>
		public uint Revision;

		/// <summary>The record's component schema ids, sorted ascending.</summary>
		public uint[] ComponentIds;

		/// <summary>The pinned SHA-256 content hash over the canonical encoding.</summary>
		public byte[] ContentHash;

		/// <summary>The record's owning component-ownership domain.</summary>
		public string OwningDomain;
	}

	/// <summary>
	/// One persisted flyweight registry snapshot: the flyweight schema version,
	/// the issuing registry's epoch, the component catalog, every published
	/// record's identity and pinned content hash, the versioned encoded
	/// component-value payloads, and the registry allocator state (slot count,
	/// per-slot generations, and the free-slot stack, top of stack first).
	/// </summary>
	public sealed class PersistedIntrinsicRegistry
	{
		/// <summary>The flyweight snapshot schema version.</summary>
		public int SchemaVersion;

		/// <summary>The issuing registry's epoch.</summary>
		public uint RegistryEpoch;

		/// <summary>The component registrations, sorted by component schema id.</summary>
		public PersistedIntrinsicComponentRegistration[] Registrations;

		/// <summary>The published records, sorted by slot.</summary>
		public PersistedIntrinsicRecord[] Records;

		/// <summary>
		/// The versioned encoded component-value payloads: a JSON array parallel
		/// to the records, whose entries are JSON string arrays parallel to each
		/// record's component schema ids, every leaf being the JSON of one
		/// component value. Decoded through the target registry's own component
		/// registrations at load.
		/// </summary>
		public string EncodedComponentValues;

		/// <summary>The slot count at capture time.</summary>
		public int SlotCount;

		/// <summary>The generation of every slot ever issued, indexed by slot.</summary>
		public uint[] Generations;

		/// <summary>The free slots at capture time, top of stack first.</summary>
		public int[] FreeSlots;
	}

	/// <summary>
	/// One persisted flyweight binding declaration: the bound entity's domain
	/// reference primitives, the exact record reference the binding holds, the
	/// binding version, and the current suppression state.
	/// </summary>
	public struct PersistedIntrinsicBinding
	{
		/// <summary>The bound entity's domain reference id.</summary>
		public long EntityId;

		/// <summary>The bound entity's domain reference generation.</summary>
		public int EntityGeneration;

		/// <summary>The bound entity's domain reference world id.</summary>
		public int EntityWorldId;

		/// <summary>The referenced record's registry epoch.</summary>
		public uint RecordRegistryEpoch;

		/// <summary>The referenced record's registry slot.</summary>
		public int RecordSlot;

		/// <summary>The referenced record's slot generation.</summary>
		public uint RecordGeneration;

		/// <summary>The referenced record's revision.</summary>
		public uint RecordRevision;

		/// <summary>The binding version at capture time.</summary>
		public uint Version;

		/// <summary>The inline suppression mask.</summary>
		public ulong SuppressionMask;

		/// <summary>
		/// The out-of-band suppressed component ordinals, sorted ascending; null
		/// when empty.
		/// </summary>
		public int[] SuppressionSpill;
	}

	/// <summary>
	/// One persisted domain's flyweight binding declarations: the domain id and
	/// every resolvable binding on that domain, sorted by the entity's domain
	/// reference.
	/// </summary>
	public sealed class PersistedIntrinsicDomainBinding
	{
		/// <summary>The captured domain id.</summary>
		public int DomainId;

		/// <summary>The domain's binding declarations.</summary>
		public PersistedIntrinsicBinding[] Bindings;
	}

	/// <summary>
	/// Versioned persistence for universe snapshots: serializes a captured
	/// complete declared universe state into a self-contained versioned payload
	/// and restores a payload through the settled restore transaction.
	/// <para>
	/// The persisted format is a versioned DTO envelope
	/// (<see cref="UniverseSnapshotRecord"/>) — not the raw in-memory record:
	/// component types are carried as names resolved by the consumer-supplied
	/// resolver at load, and component values are carried as the serialized
	/// captured values produced under the domains' declared copy policies. The
	/// flyweight registry payloads ride as a versioned encoded string decoded at
	/// load through the target registry's own component registrations; a
	/// registry section whose registry is not attached, or whose payloads do not
	/// decode, rejects the record before any write.
	/// </para>
	/// <para>
	/// Serialization boundary:
	/// <list type="bullet">
	/// <item><description>
	/// <see cref="Save"/> captures through the store's capture barrier — the
	/// universe must be quiescent (no pending structural command, despawn in
	/// progress, in-flight deferred attach/detach, or in-flight scheduled
	/// work) — and serializes the captured snapshot. Persistence does not
	/// bypass the barrier.
	/// </description></item>
	/// <item><description>
	/// <see cref="Load"/> validates the envelope (schema version, universe id,
	/// structural integrity — every declared collection must be present —,
	/// component-type resolution, and the flyweight sections: every registry
	/// section must pair with an attached registry source whose payloads decode
	/// through its component registrations), the complete restore plan, and
	/// that the captured domains cover every domain registered on the universe
	/// before any ring write, retains the record and its per-domain world
	/// snapshots under the same retention rules as a capture, then applies the
	/// captured state and reconciles every domain through the settled restore
	/// transaction — one reconcile engine and one copy-policy path.
	/// </description></item>
	/// <item><description>
	/// The target universe must be configured to match the captured record: the
	/// same universe id, its domains registered with the captured world
	/// identities, and the captured component-ownership registrations,
	/// projected-component definitions, and bridge-projection registrations
	/// present (the settled restore-plan validation).
	/// </description></item>
	/// </list>
	/// </para>
	/// <para>
	/// Serialization determinism: the captured snapshot's arrays are sorted at
	/// capture and the serializer writes members in declaration order, so the
	/// same captured state produces the same payload within a runtime.
	/// Cross-runtime byte-for-byte stability is not claimed; the contract is
	/// round-trip fidelity.
	/// </para>
	/// <para>
	/// Reference-type values are persisted as serialized captured values: a
	/// translator-isolated value round-trips as an isolated copy, and a
	/// shareable value round-trips as a new instance carrying the captured
	/// value — the in-memory aliasing promise does not extend across a
	/// persistence boundary.
	/// </para>
	/// <para>
	/// Single-threaded contract: drive save and load from one thread, like the
	/// universe and the snapshot store.
	/// </para>
	/// </summary>
	public sealed class UniverseSnapshotPersistence
	{
		private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions
		{
			IncludeFields = true,
			Converters = { new ReadonlyFieldStructConverterFactory() }
		};

		private readonly UniverseSnapshotStore _store;
		private readonly Func<string, Type> _resolveComponentType;

		/// <summary>
		/// Creates a persistence surface over a universe snapshot store.
		/// </summary>
		/// <param name="store">The store whose captured snapshots are persisted and
		/// whose restore transaction loads them.</param>
		/// <param name="resolveComponentType">Resolves a persisted component type
		/// name (the full name written at capture) to the runtime type; returning
		/// null for a name rejects the record honestly.</param>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="store"/> or <paramref name="resolveComponentType"/> is
		/// null.
		/// </exception>
		public UniverseSnapshotPersistence(
			UniverseSnapshotStore store,
			Func<string, Type> resolveComponentType)
		{
			_store = store ?? throw new ArgumentNullException(nameof(store));
			_resolveComponentType = resolveComponentType
				?? throw new ArgumentNullException(nameof(resolveComponentType));
		}

		/// <summary>
		/// Captures the complete declared universe state at
		/// <paramref name="tick"/> through the store's capture barrier and
		/// serializes the captured snapshot into a versioned payload. The barrier
		/// throws when the universe is disposed, is not quiescent (a pending
		/// structural command, a despawn in progress, an in-flight deferred
		/// attach/detach, or in-flight scheduled work), or when a domain's
		/// reference-type component value has no declared copy policy — a rejected
		/// save writes nothing. Serialization throws a
		/// <see cref="NotSupportedException"/> when a captured component value's
		/// type cannot be serialized by the runtime JSON serializer; the consumer
		/// must then declare a copy policy or replace the component type.
		/// </summary>
		/// <param name="tick">The tick to capture and persist.</param>
		/// <returns>The versioned payload.</returns>
		/// <exception cref="InvalidOperationException">
		/// The universe is disposed, not quiescent, or a domain's capture failed.
		/// </exception>
		/// <exception cref="NotSupportedException">
		/// A captured component value's type cannot be serialized.
		/// </exception>
		public byte[] Save(uint tick)
		{
		_store.Capture(tick);

		if (!_store.TryGet(tick, out var snapshot))
		{
			throw new InvalidOperationException(
				$"The universe snapshot store does not hold the just-captured tick {tick}.");
		}

		return JsonSerializer.SerializeToUtf8Bytes(ToRecord(snapshot), SerializerOptions);
		}

		/// <summary>
		/// Deserializes a payload and restores the captured state through the
		/// settled restore transaction. The envelope is validated (schema version,
		/// universe id, structural integrity — every declared collection must be
		/// present, so a header-only or truncated record is rejected —,
		/// component-type resolution) and the complete restore plan is validated
		/// before any ring write; the record's captured domains must cover every
		/// domain registered on the universe (mirroring the capture's
		/// all-registered-domains invariant), so a forged record naming fewer
		/// domains than the universe registers is rejected before any ring write;
		/// the record and its per-domain world snapshots are then retained under
		/// the same retention rules as a capture, and the captured canonical state
		/// is applied and every domain reconciled through the settled restore path.
		/// <para>
		/// Returns false when the payload is empty, corrupt, or truncated; carries
		/// an unsupported schema version (the migration path is deliberately
		/// deferred: a single-version envelope rejects every other version); names
		/// a different universe; omits a declared collection; carries a component
		/// type the resolver cannot resolve or an undefined enumeration value; or
		/// the restore plan is invalid, a domain is not registered, the captured
		/// domains do not cover every registered domain, or any reconcile step
		/// fails. Throws when a required domain respawn fails (the settled respawn
		/// contract). A validation-phase failure writes nothing; a reconcile-phase
		/// failure follows the settled restore contract — the universe must not be
		/// trusted until a subsequent restore succeeds.
		/// </para>
		/// <para>
		/// The envelope imposes no size limit: a hostile transport must bound the
		/// payload size before calling <see cref="Load"/>.
		/// </para>
		/// </summary>
		/// <param name="payload">The payload produced by <see cref="Save"/>.</param>
		/// <returns>True when the state was restored; false when the record was
		/// rejected or a reconcile step failed.</returns>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="payload"/> is null.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// A required domain respawn failed during reconcile.
		/// </exception>
		public bool Load(byte[] payload)
		{
		if (payload == null)
			throw new ArgumentNullException(nameof(payload));

		UniverseSnapshotRecord record;

		try
		{
			record = JsonSerializer.Deserialize<UniverseSnapshotRecord>(payload, SerializerOptions);
		}
		catch (JsonException)
		{
			return false;
		}
		catch (NotSupportedException)
		{
			return false;
		}

		if (record == null
			|| record.SchemaVersion != UniverseSnapshotStore.CurrentSchemaVersion)
			return false;

		UniverseSnapshot snapshot;

		try
		{
			snapshot = FromRecord(record);
		}
		catch (JsonException)
		{
			return false;
		}
		catch (NotSupportedException)
		{
			return false;
		}

		if (snapshot == null)
			return false;

		return _store.RestoreLoadedSnapshot(snapshot);
		}

		// ------------------------------------------------------------------
		// Capture-to-record conversion (serialization).
		// ------------------------------------------------------------------

		private static UniverseSnapshotRecord ToRecord(UniverseSnapshot snapshot)
		{
		return new UniverseSnapshotRecord
		{
			SchemaVersion = snapshot.SchemaVersion,
			Tick = snapshot.Tick,
			UniverseId = snapshot.UniverseId,
			NextCanonicalId = snapshot.NextCanonicalId,
			NextMembershipToken = snapshot.NextMembershipToken,
			CanonicalEntities = ToCanonicalRecords(snapshot.CanonicalEntities),
			CanonicalGenerations = ToGenerationRecords(snapshot.CanonicalGenerations),
			CanonicalFreeSlots = snapshot.CanonicalFreeSlots == null
				? Array.Empty<long>()
				: (long[])snapshot.CanonicalFreeSlots.Clone(),
			ComponentOwnerships = ToOwnershipRecords(snapshot.ComponentOwnerships),
			ProjectedComponents = ToProjectionRecords(snapshot.ProjectedComponents),
			RegisteredBridgeSourceDomains = snapshot.RegisteredBridgeSourceDomains == null
				? Array.Empty<int>()
				: (int[])snapshot.RegisteredBridgeSourceDomains.Clone(),
			AttachLedger = ToLedgerRecords(snapshot.AttachLedger),
			Relations = ToRelationRecords(snapshot.Relations),
			Domains = ToDomainRecords(snapshot.Domains),
			FlyweightRegistries = ToFlyweightRegistryRecords(snapshot.FlyweightRegistries),
			FlyweightBindings = ToFlyweightBindingRecords(snapshot.FlyweightBindings)
		};
		}

		private static PersistedCanonicalEntity[] ToCanonicalRecords(CanonicalEntitySnapshot[] canonical)
		{
		var count = canonical?.Length ?? 0;
		var records = new PersistedCanonicalEntity[count];

		for (int i = 0; i < count; i++)
		{
			ref var source = ref canonical[i];
			var membershipCount = source.Memberships?.Length ?? 0;
			var memberships = new PersistedDomainMembership[membershipCount];

			for (int j = 0; j < membershipCount; j++)
			{
				ref var membership = ref source.Memberships[j];
				memberships[j] = new PersistedDomainMembership
				{
					EntityId = membership.Entity.Id,
					EntityGeneration = membership.Entity.Generation,
					EntityUniverseId = membership.Entity.UniverseId,
					DomainId = membership.DomainId,
					DomainRefId = membership.DomainRef.Id,
					DomainRefGeneration = membership.DomainRef.Generation,
					DomainRefWorldId = membership.DomainRef.WorldId,
					State = membership.State,
					OperationToken = membership.OperationToken
				};
			}

			records[i] = new PersistedCanonicalEntity
			{
				Id = source.Entity.Id,
				Generation = source.Entity.Generation,
				UniverseId = source.Entity.UniverseId,
				Scope = source.Scope,
				PrimaryDomainId = source.PrimaryDomainId,
				Memberships = memberships
			};
		}

		return records;
		}

		private static PersistedSlotGeneration[] ToGenerationRecords(UniverseSlotGeneration[] generations)
		{
		var count = generations?.Length ?? 0;
		var records = new PersistedSlotGeneration[count];

		for (int i = 0; i < count; i++)
		{
			records[i] = new PersistedSlotGeneration
			{
				Id = generations[i].Id,
				Generation = generations[i].Generation
			};
		}

		return records;
		}

		private static PersistedComponentOwnership[] ToOwnershipRecords(UniverseOwnershipEntry[] owners)
		{
		var count = owners?.Length ?? 0;
		var records = new PersistedComponentOwnership[count];

		for (int i = 0; i < count; i++)
		{
			records[i] = new PersistedComponentOwnership
			{
				ComponentType = TypeName(owners[i].ComponentType),
				DomainId = owners[i].DomainId
			};
		}

		return records;
		}

		private static PersistedProjectedComponent[] ToProjectionRecords(UniverseProjectionEntry[] projections)
		{
		var count = projections?.Length ?? 0;
		var records = new PersistedProjectedComponent[count];

		for (int i = 0; i < count; i++)
		{
			records[i] = new PersistedProjectedComponent
			{
				ComponentType = TypeName(projections[i].ComponentType),
				SourceDomainId = projections[i].SourceDomainId,
				TargetDomainId = projections[i].TargetDomainId
			};
		}

		return records;
		}

		private static PersistedAttachLedgerEntry[] ToLedgerRecords(UniverseAttachLedgerEntry[] ledger)
		{
		var count = ledger?.Length ?? 0;
		var records = new PersistedAttachLedgerEntry[count];

		for (int i = 0; i < count; i++)
		{
			ref var source = ref ledger[i];
			records[i] = new PersistedAttachLedgerEntry
			{
				EntityId = source.Entity.Id,
				EntityGeneration = source.Entity.Generation,
				EntityUniverseId = source.Entity.UniverseId,
				DomainId = source.DomainId,
				OperationId = source.OperationId
			};
		}

		return records;
		}

		private static PersistedRelationEdge[] ToRelationRecords(UniverseRelationEdge[] relations)
		{
		var count = relations?.Length ?? 0;
		var records = new PersistedRelationEdge[count];

		for (int i = 0; i < count; i++)
		{
			ref var source = ref relations[i];
			records[i] = new PersistedRelationEdge
			{
				SourceId = source.Source.Id,
				SourceGeneration = source.Source.Generation,
				SourceUniverseId = source.Source.UniverseId,
				Key = source.Key,
				TargetId = source.Target.Id,
				TargetGeneration = source.Target.Generation,
				TargetUniverseId = source.Target.UniverseId
			};
		}

		return records;
		}

		private static PersistedUniverseDomain[] ToDomainRecords(UniverseDomainSnapshot[] domains)
		{
		var count = domains?.Length ?? 0;
		var records = new PersistedUniverseDomain[count];

		for (int i = 0; i < count; i++)
		{
			records[i] = new PersistedUniverseDomain
			{
				DomainId = domains[i].DomainId,
				World = ToWorldRecord(domains[i].World)
			};
		}

		return records;
		}

		private static PersistedIntrinsicRegistry[] ToFlyweightRegistryRecords(IntrinsicRegistrySnapshot[] snapshots)
		{
		var count = snapshots?.Length ?? 0;
		var records = new PersistedIntrinsicRegistry[count];

		for (int i = 0; i < count; i++)
		{
			var snapshot = snapshots[i];

			if (snapshot == null)
			{
				records[i] = null;
				continue;
			}

			var registrationCount = snapshot.Registrations?.Length ?? 0;
			var registrations = new PersistedIntrinsicComponentRegistration[registrationCount];

			for (int j = 0; j < registrationCount; j++)
			{
				var registration = snapshot.Registrations[j];

				registrations[j] = registration == null
					? default
					: new PersistedIntrinsicComponentRegistration
					{
						ComponentId = registration.ComponentId,
						ComponentType = registration.ComponentType,
						Ordinal = registration.Ordinal,
						OwningDomain = registration.OwningDomain,
						HasPayloadPolicy = registration.HasPayloadPolicy
					};
			}

			var persistedRecordCount = snapshot.Records?.Length ?? 0;
			var persistedRecords = new PersistedIntrinsicRecord[persistedRecordCount];

			for (int j = 0; j < persistedRecordCount; j++)
			{
				var record = snapshot.Records[j];

				persistedRecords[j] = record == null
					? default
					: new PersistedIntrinsicRecord
					{
						Slot = record.Slot,
						Generation = record.Generation,
						DefinitionId = record.DefinitionId,
						Revision = record.Revision,
						ComponentIds = record.ComponentIds == null
							? Array.Empty<uint>()
							: (uint[])record.ComponentIds.Clone(),
						ContentHash = record.ContentHash == null
							? Array.Empty<byte>()
							: (byte[])record.ContentHash.Clone(),
						OwningDomain = record.OwningDomain
					};
			}

			records[i] = new PersistedIntrinsicRegistry
			{
				SchemaVersion = snapshot.SchemaVersion,
				RegistryEpoch = snapshot.RegistryEpoch,
				Registrations = registrations,
				Records = persistedRecords,
				EncodedComponentValues = IntrinsicRegistrySnapshot.EncodeComponentValues(snapshot),
				SlotCount = snapshot.SlotCount,
				Generations = snapshot.Generations == null
					? Array.Empty<uint>()
					: (uint[])snapshot.Generations.Clone(),
				FreeSlots = snapshot.FreeSlots == null
					? Array.Empty<int>()
					: (int[])snapshot.FreeSlots.Clone()
			};
		}

		return records;
		}

		private static PersistedIntrinsicDomainBinding[] ToFlyweightBindingRecords(IntrinsicDomainBindingSnapshot[] sections)
		{
		var count = sections?.Length ?? 0;
		var records = new PersistedIntrinsicDomainBinding[count];

		for (int i = 0; i < count; i++)
		{
			var section = sections[i];

			if (section == null)
			{
				records[i] = null;
				continue;
			}

			var bindingCount = section.Bindings?.Length ?? 0;
			var bindings = new PersistedIntrinsicBinding[bindingCount];

			for (int j = 0; j < bindingCount; j++)
			{
				var binding = section.Bindings[j];

				bindings[j] = binding == null
					? default
					: new PersistedIntrinsicBinding
					{
						EntityId = binding.EntityId,
						EntityGeneration = binding.EntityGeneration,
						EntityWorldId = binding.EntityWorldId,
						RecordRegistryEpoch = binding.RecordRegistryEpoch,
						RecordSlot = binding.RecordSlot,
						RecordGeneration = binding.RecordGeneration,
						RecordRevision = binding.RecordRevision,
						Version = binding.Version,
						SuppressionMask = binding.SuppressionMask,
						SuppressionSpill = binding.SuppressionSpill == null
							? null
							: (int[])binding.SuppressionSpill.Clone()
					};
			}

			records[i] = new PersistedIntrinsicDomainBinding
			{
				DomainId = section.DomainId,
				Bindings = bindings
			};
		}

		return records;
		}

		private static PersistedWorld ToWorldRecord(WorldSnapshot world)
		{
		if (world == null)
			return null;

		var entityCount = world.Entities?.Length ?? 0;
		var entities = new PersistedEntity[entityCount];

		for (int i = 0; i < entityCount; i++)
		{
			ref var source = ref world.Entities[i];
			var componentCount = source.Components?.Length ?? 0;
			var components = new PersistedComponent[componentCount];

			for (int j = 0; j < componentCount; j++)
			{
				ref var component = ref source.Components[j];
				components[j] = new PersistedComponent
				{
					Type = TypeName(component.Type),
					Value = component.Value == null
						? null
						: JsonSerializer.Serialize(component.Value, component.Value.GetType(), SerializerOptions)
				};
			}

			entities[i] = new PersistedEntity
			{
				Ref = ToEntityRefRecord(source.Ref),
				Ownership = source.Ownership,
				Components = components
			};
		}

		var excludedCount = world.ExcludedEntityRefs?.Length ?? 0;
		var excluded = new PersistedEntityRef[excludedCount];

		for (int i = 0; i < excludedCount; i++)
			excluded[i] = ToEntityRefRecord(world.ExcludedEntityRefs[i]);

		return new PersistedWorld
		{
			Tick = world.Tick,
			WorldId = world.WorldId,
			Entities = entities,
			ExcludedEntityRefs = excluded
		};
		}

		private static PersistedEntityRef ToEntityRefRecord(EntityRef reference)
		{
		return new PersistedEntityRef
		{
			Id = reference.Id,
			Generation = reference.Generation,
			WorldId = reference.WorldId
		};
		}

		private static string TypeName(Type componentType)
		{
		return componentType?.FullName ?? componentType?.Name;
		}

		// ------------------------------------------------------------------
		// Record-to-capture conversion (deserialization). A null return rejects
		// the record: an absent (forged or truncated) collection, an unresolvable
		// component type name, or an undefined enumeration value. A genuine save
		// always emits every collection, so no legitimate payload is lost.
		// ------------------------------------------------------------------

		private UniverseSnapshot FromRecord(UniverseSnapshotRecord record)
		{
		if (record.CanonicalEntities == null
			|| record.CanonicalGenerations == null
			|| record.CanonicalFreeSlots == null
			|| record.ComponentOwnerships == null
			|| record.ProjectedComponents == null
			|| record.RegisteredBridgeSourceDomains == null
			|| record.AttachLedger == null
			|| record.Relations == null
			|| record.Domains == null
			|| record.FlyweightRegistries == null
			|| record.FlyweightBindings == null)
			return null;

		var snapshot = new UniverseSnapshot
		{
			SchemaVersion = record.SchemaVersion,
			Tick = record.Tick,
			UniverseId = record.UniverseId,
			NextCanonicalId = record.NextCanonicalId,
			NextMembershipToken = record.NextMembershipToken
		};

		snapshot.CanonicalEntities = FromCanonicalRecords(record.CanonicalEntities);
		if (snapshot.CanonicalEntities == null)
			return null;

		var generationCount = record.CanonicalGenerations.Length;
		var generations = new UniverseSlotGeneration[generationCount];

		for (int i = 0; i < generationCount; i++)
		{
			generations[i] = new UniverseSlotGeneration
			{
				Id = record.CanonicalGenerations[i].Id,
				Generation = record.CanonicalGenerations[i].Generation
			};
		}

		snapshot.CanonicalGenerations = generations;

		snapshot.CanonicalFreeSlots = (long[])record.CanonicalFreeSlots.Clone();

		var ownerCount = record.ComponentOwnerships.Length;
		var owners = new UniverseOwnershipEntry[ownerCount];

		for (int i = 0; i < ownerCount; i++)
		{
			var type = ResolveType(record.ComponentOwnerships[i].ComponentType);
			if (type == null)
				return null;

			owners[i] = new UniverseOwnershipEntry
			{
				ComponentType = type,
				DomainId = record.ComponentOwnerships[i].DomainId
			};
		}

		snapshot.ComponentOwnerships = owners;

		var projectionCount = record.ProjectedComponents.Length;
		var projections = new UniverseProjectionEntry[projectionCount];

		for (int i = 0; i < projectionCount; i++)
		{
			var type = ResolveType(record.ProjectedComponents[i].ComponentType);
			if (type == null)
				return null;

			projections[i] = new UniverseProjectionEntry
			{
				ComponentType = type,
				SourceDomainId = record.ProjectedComponents[i].SourceDomainId,
				TargetDomainId = record.ProjectedComponents[i].TargetDomainId
			};
		}

		snapshot.ProjectedComponents = projections;

		snapshot.RegisteredBridgeSourceDomains = (int[])record.RegisteredBridgeSourceDomains.Clone();

		var ledgerCount = record.AttachLedger.Length;
		var ledger = new UniverseAttachLedgerEntry[ledgerCount];

		for (int i = 0; i < ledgerCount; i++)
		{
			ref var source = ref record.AttachLedger[i];
			ledger[i] = new UniverseAttachLedgerEntry
			{
				Entity = new UniverseEntityRef(source.EntityId, source.EntityGeneration, source.EntityUniverseId),
				DomainId = source.DomainId,
				OperationId = source.OperationId
			};
		}

		snapshot.AttachLedger = ledger;

		var relationCount = record.Relations.Length;
		var relations = new UniverseRelationEdge[relationCount];

		for (int i = 0; i < relationCount; i++)
		{
			ref var source = ref record.Relations[i];
			relations[i] = new UniverseRelationEdge(
				new UniverseEntityRef(source.SourceId, source.SourceGeneration, source.SourceUniverseId),
				source.Key,
				new UniverseEntityRef(source.TargetId, source.TargetGeneration, source.TargetUniverseId));
		}

		snapshot.Relations = relations;

		var domainCount = record.Domains.Length;
		var domains = new UniverseDomainSnapshot[domainCount];

		for (int i = 0; i < domainCount; i++)
		{
			if (record.Domains[i] == null)
				return null;

			var world = FromWorldRecord(record.Domains[i].World);
			if (world == null)
				return null;

			domains[i] = new UniverseDomainSnapshot
			{
				DomainId = record.Domains[i].DomainId,
				World = world
			};
		}

		snapshot.Domains = domains;

		var flyweightRegistries = FromFlyweightRegistryRecords(record.FlyweightRegistries);
		if (flyweightRegistries == null)
			return null;

		snapshot.FlyweightRegistries = flyweightRegistries;

		var flyweightBindings = FromFlyweightBindingRecords(record.FlyweightBindings);
		if (flyweightBindings == null)
			return null;

		snapshot.FlyweightBindings = flyweightBindings;

		return snapshot;
		}

		private IntrinsicRegistrySnapshot[] FromFlyweightRegistryRecords(PersistedIntrinsicRegistry[] records)
		{
		var count = records.Length;
		var snapshots = new IntrinsicRegistrySnapshot[count];

		for (int i = 0; i < count; i++)
		{
			ref var record = ref records[i];

			if (record == null
				|| record.Registrations == null
				|| record.Records == null
				|| record.Generations == null
				|| record.FreeSlots == null
				|| record.EncodedComponentValues == null)
				return null;

			var registrations = new IntrinsicComponentRegistrationSnapshot[record.Registrations.Length];

			for (int j = 0; j < record.Registrations.Length; j++)
			{
				ref var persisted = ref record.Registrations[j];

				registrations[j] = new IntrinsicComponentRegistrationSnapshot
				{
					ComponentId = persisted.ComponentId,
					ComponentType = persisted.ComponentType,
					Ordinal = persisted.Ordinal,
					OwningDomain = persisted.OwningDomain,
					HasPayloadPolicy = persisted.HasPayloadPolicy
				};
			}

			var persistedRecords = new IntrinsicRecordSnapshot[record.Records.Length];

			for (int j = 0; j < record.Records.Length; j++)
			{
				ref var persisted = ref record.Records[j];

				persistedRecords[j] = new IntrinsicRecordSnapshot
				{
					Slot = persisted.Slot,
					Generation = persisted.Generation,
					DefinitionId = persisted.DefinitionId,
					Revision = persisted.Revision,
					ComponentIds = persisted.ComponentIds == null
						? Array.Empty<uint>()
						: (uint[])persisted.ComponentIds.Clone(),
					ComponentValues = null,
					ContentHash = persisted.ContentHash == null
						? Array.Empty<byte>()
						: (byte[])persisted.ContentHash.Clone(),
					OwningDomain = persisted.OwningDomain
				};
			}

			var snapshot = new IntrinsicRegistrySnapshot
			{
				SchemaVersion = record.SchemaVersion,
				RegistryEpoch = record.RegistryEpoch,
				Registrations = registrations,
				Records = persistedRecords,
				SlotCount = record.SlotCount,
				Generations = (uint[])record.Generations.Clone(),
				FreeSlots = (int[])record.FreeSlots.Clone()
			};

			// Decode the versioned payloads through the attached registry that
			// issued this epoch: a record whose registry is not attached, or
			// whose payloads do not decode through its component registrations,
			// is rejected before any write — never substituted or defaulted.
			var source = _store.FindFlyweightRegistrySource(snapshot.RegistryEpoch);

			if (source == null)
				return null;

			if (!source.TryDecodeSnapshotRecords(snapshot, record.EncodedComponentValues, out _))
				return null;

			snapshots[i] = snapshot;
		}

		return snapshots;
		}

		private IntrinsicDomainBindingSnapshot[] FromFlyweightBindingRecords(PersistedIntrinsicDomainBinding[] records)
		{
		var count = records.Length;
		var sections = new IntrinsicDomainBindingSnapshot[count];

		for (int i = 0; i < count; i++)
		{
			ref var record = ref records[i];

			if (record == null || record.Bindings == null)
				return null;

			var bindings = new IntrinsicBindingSnapshot[record.Bindings.Length];

			for (int j = 0; j < record.Bindings.Length; j++)
			{
				ref var persisted = ref record.Bindings[j];

				bindings[j] = new IntrinsicBindingSnapshot
				{
					EntityId = persisted.EntityId,
					EntityGeneration = persisted.EntityGeneration,
					EntityWorldId = persisted.EntityWorldId,
					RecordRegistryEpoch = persisted.RecordRegistryEpoch,
					RecordSlot = persisted.RecordSlot,
					RecordGeneration = persisted.RecordGeneration,
					RecordRevision = persisted.RecordRevision,
					Version = persisted.Version,
					SuppressionMask = persisted.SuppressionMask,
					SuppressionSpill = persisted.SuppressionSpill == null
						? null
						: (int[])persisted.SuppressionSpill.Clone()
				};
			}

			sections[i] = new IntrinsicDomainBindingSnapshot
			{
				DomainId = record.DomainId,
				Bindings = bindings
			};
		}

		return sections;
		}

		private static CanonicalEntitySnapshot[] FromCanonicalRecords(PersistedCanonicalEntity[] records)
		{
		var count = records.Length;
		var canonical = new CanonicalEntitySnapshot[count];

		for (int i = 0; i < count; i++)
		{
			ref var source = ref records[i];

			if (source.Memberships == null)
				return null;

			if (!Enum.IsDefined(typeof(EEntityScope), source.Scope))
				return null;

			var membershipCount = source.Memberships.Length;
			var memberships = new DomainMembership[membershipCount];

			for (int j = 0; j < membershipCount; j++)
			{
				ref var membership = ref source.Memberships[j];

				if (!Enum.IsDefined(typeof(EDomainMembershipState), membership.State))
					return null;

				memberships[j] = new DomainMembership(
					new UniverseEntityRef(
						membership.EntityId,
						membership.EntityGeneration,
						membership.EntityUniverseId),
					membership.DomainId,
					new EntityRef(
						membership.DomainRefId,
						membership.DomainRefGeneration,
						membership.DomainRefWorldId),
					membership.State,
					membership.OperationToken);
			}

			canonical[i] = new CanonicalEntitySnapshot(
				new UniverseEntityRef(source.Id, source.Generation, source.UniverseId),
				source.Scope,
				source.PrimaryDomainId,
				memberships);
		}

		return canonical;
		}

		private WorldSnapshot FromWorldRecord(PersistedWorld record)
		{
		if (record == null
			|| record.Entities == null
			|| record.ExcludedEntityRefs == null)
			return null;

		var entityCount = record.Entities.Length;
		var entities = new EntitySnapshot[entityCount];

		for (int i = 0; i < entityCount; i++)
		{
			ref var source = ref record.Entities[i];

			if (source.Components == null)
				return null;

			if (!Enum.IsDefined(typeof(EEntityOwnership), source.Ownership))
				return null;

			var componentCount = source.Components.Length;
			var components = new CapturedComponent[componentCount];

			for (int j = 0; j < componentCount; j++)
			{
				ref var component = ref source.Components[j];
				var type = ResolveType(component.Type);
				if (type == null)
					return null;

				object value = null;
				if (component.Value != null)
					value = JsonSerializer.Deserialize(component.Value, type, SerializerOptions);

				components[j] = new CapturedComponent
				{
					Type = type,
					Value = value
				};
			}

			entities[i] = new EntitySnapshot
			{
				Ref = new EntityRef(source.Ref.Id, source.Ref.Generation, source.Ref.WorldId),
				Ownership = source.Ownership,
				Components = components
			};
		}

		var excludedCount = record.ExcludedEntityRefs.Length;
		var excluded = new EntityRef[excludedCount];

		for (int i = 0; i < excludedCount; i++)
		{
			excluded[i] = new EntityRef(
				record.ExcludedEntityRefs[i].Id,
				record.ExcludedEntityRefs[i].Generation,
				record.ExcludedEntityRefs[i].WorldId);
		}

		return new WorldSnapshot
		{
			Tick = record.Tick,
			WorldId = record.WorldId,
			Entities = entities,
			ExcludedEntityRefs = excluded
		};
		}

		private Type ResolveType(string typeName)
		{
		if (string.IsNullOrEmpty(typeName))
			return null;

		return _resolveComponentType(typeName);
		}
	}

	/// <summary>
	/// Factory for the readonly-field struct converter: resolves every value
	/// type carrying public readonly instance fields to a per-type converter.
	/// </summary>
	internal sealed class ReadonlyFieldStructConverterFactory : JsonConverterFactory
	{
		public override bool CanConvert(Type typeToConvert)
		{
			if (!typeToConvert.IsValueType || typeToConvert.IsPrimitive || typeToConvert.IsEnum)
				return false;

			foreach (var field in typeToConvert.GetFields(BindingFlags.Instance | BindingFlags.Public))
			{
				if (field.IsInitOnly)
					return true;
			}

			return false;
		}

		public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
			=> (JsonConverter)Activator.CreateInstance(
				typeof(ReadonlyFieldStructConverter<>).MakeGenericType(typeToConvert));
	}

	/// <summary>
	/// JSON converter for value types carrying public readonly instance fields:
	/// the JSON serializer writes those fields but does not write them back on
	/// deserialization (readonly fields are not settable by the serializer), so
	/// a persisted value of such a type would otherwise restore as its default.
	/// The flyweight binding component and the record reference it holds are
	/// exactly such types, and this converter is what makes a persisted binding
	/// restore its exact record reference, version, and suppression state. The
	/// converter reproduces the serializer's public-field payload shape and
	/// reconstructs values through the type's constructor when the payload fully
	/// describes it, or through field reflection otherwise. Types without public
	/// readonly fields are untouched by this converter.
	/// </summary>
	internal sealed class ReadonlyFieldStructConverter<T> : JsonConverter<T>
		where T : struct
	{
		public override T Read(
			ref Utf8JsonReader reader,
			Type typeToConvert,
			JsonSerializerOptions options)
		{
			var properties = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);

			while (reader.Read())
			{
				if (reader.TokenType == JsonTokenType.EndObject)
					break;

				if (reader.TokenType != JsonTokenType.PropertyName)
					continue;

				var name = reader.GetString();
				reader.Read();
				properties[name] = JsonSerializer.Deserialize<JsonElement>(ref reader, options);
			}

			var type = typeof(T);

			// Prefer a constructor the payload fully describes: every parameter
			// matched case-insensitively against a payload property.
			foreach (var constructor in type.GetConstructors())
			{
				var parameters = constructor.GetParameters();
				var arguments = new object[parameters.Length];
				var fullyDescribed = true;

				for (int i = 0; i < parameters.Length; i++)
				{
					var parameter = parameters[i];

					if (properties.TryGetValue(parameter.Name, out var element))
					{
						arguments[i] = DeserializeFieldValue(element, parameter.ParameterType, options);
					}
					else
					{
						fullyDescribed = false;
						arguments[i] = parameter.ParameterType.IsValueType
							? Activator.CreateInstance(parameter.ParameterType)
							: null;
					}
				}

				if (fullyDescribed)
					return (T)constructor.Invoke(arguments);
			}

			// Otherwise reconstruct through field reflection: the payload's
			// matching properties are set on an uninitialized instance.
			var instance = RuntimeHelpers.GetUninitializedObject(type);

			foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
			{
				if (properties.TryGetValue(field.Name, out var element))
					field.SetValue(instance, DeserializeFieldValue(element, field.FieldType, options));
			}

			return (T)instance;
		}

		public override void Write(
			Utf8JsonWriter writer,
			T value,
			JsonSerializerOptions options)
		{
			writer.WriteStartObject();

			foreach (var field in typeof(T).GetFields(BindingFlags.Instance | BindingFlags.Public))
			{
				var fieldValue = field.GetValue(value);

				writer.WritePropertyName(field.Name);

				if (fieldValue == null)
				{
					writer.WriteNullValue();
				}
				else if (field.FieldType.IsValueType)
				{
					JsonSerializer.Serialize(writer, fieldValue, field.FieldType, options);
				}
				else
				{
					JsonSerializer.Serialize(writer, fieldValue, fieldValue.GetType(), options);
				}
			}

			writer.WriteEndObject();
		}

		private static object DeserializeFieldValue(
			JsonElement element,
			Type fieldType,
			JsonSerializerOptions options)
		{
			if (element.ValueKind == JsonValueKind.Null)
				return fieldType.IsValueType ? Activator.CreateInstance(fieldType) : null;

			return JsonSerializer.Deserialize(element.GetRawText(), fieldType, options);
		}
	}
}
