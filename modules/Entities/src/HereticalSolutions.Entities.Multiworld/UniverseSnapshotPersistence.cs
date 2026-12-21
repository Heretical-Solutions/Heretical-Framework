using System;
using System.Collections.Generic;
using System.Text.Json;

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
	/// declared copy policies, and declared capture exclusions).
	/// </para>
	/// <para>
	/// Outside the persisted contract — the same exclusions as the snapshot
	/// contract: RNG state, system-internal state, event queues, network state,
	/// view bindings, prototype links, stasis membership, and bridge projection
	/// mappings are NOT persisted.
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
	/// Versioned persistence for universe snapshots: serializes a captured
	/// complete declared universe state into a self-contained versioned payload
	/// and restores a payload through the settled restore transaction.
	/// <para>
	/// The persisted format is a versioned DTO envelope
	/// (<see cref="UniverseSnapshotRecord"/>) — not the raw in-memory record:
	/// component types are carried as names resolved by the consumer-supplied
	/// resolver at load, and component values are carried as the serialized
	/// captured values produced under the domains' declared copy policies.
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
	/// component-type resolution), the complete restore plan, and that the
	/// captured domains cover every domain registered on the universe before
	/// any ring write, retains the record and its per-domain world snapshots
	/// under the same retention rules as a capture, then applies the captured
	/// state and reconciles every domain through the settled restore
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
			IncludeFields = true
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
			Domains = ToDomainRecords(snapshot.Domains)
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
			|| record.Domains == null)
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

		return snapshot;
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
}
