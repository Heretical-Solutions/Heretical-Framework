using System;
using System.Collections.Generic;

using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// Minimal entity universe coordinator: owns one universe of canonical
	/// entities, each identified by a generation-safe <see cref="UniverseEntityRef"/>
	/// that is separate from every backend-native and domain-entity identity
	/// space. Domains are registered entity managers; a canonical spawn creates
	/// an eager primary membership in one domain, and additional domains are
	/// attached explicitly — synchronously or through the deferred
	/// attach/detach protocols, whose delayed completions are validated against
	/// the membership operation token. Structural changes can be queued during
	/// iteration and applied at the declared drain boundary under a fixed
	/// catch-up budget. One owning domain may be registered per mutable
	/// component type, and spawn overrides must carry component types owned by
	/// the primary domain.
	///
	/// Lifecycle policy: canonical spawn creates the primary membership
	/// eagerly; secondary memberships are attached by explicit request; a
	/// primary membership is never detached in isolation (primary removal is a
	/// canonical despawn), so no operation can silently produce an
	/// authority-less entity. Despawning a canonical entity tombstones its
	/// memberships before any native destruction, destroys each domain entity
	/// through its domain manager with the full recorded reference, removes
	/// registered bridge projections of the despawned domain entities through
	/// the registered projection path, then retires the canonical slot with a
	/// generation bump — so a stale reference can never destroy a recycled
	/// replacement.
	///
	/// Failure honesty: ordinary stale, foreign, or unknown references fail
	/// with false from every Try/Has/Is query; programmer-contract violations
	/// (null arguments, unknown domains, non-positive universe ids) throw.
	/// A canonical spawn that fails anywhere leaves no partial record: the
	/// domain spawn runs first (the manager pipeline rolls back its own native
	/// state on failure), and the canonical record and membership commit only
	/// after the domain entity exists.
	///
	/// Single-threaded contract: the universe is not thread-safe. Drive
	/// structural operations (spawn, attach, detach, despawn, registration,
	/// command queueing, and drains) from one thread.
	/// </summary>
	public sealed partial class EntityUniverse : IDisposable
	{
		/// <summary>
		/// One canonical entity record: the full reference, the retained
		/// spawn scope, the primary domain, and the per-domain memberships.
		/// </summary>
		private sealed class CanonicalRecord
		{
			public UniverseEntityRef Ref;

			public EEntityScope Scope;

			public int PrimaryDomainId;

			public readonly Dictionary<int, DomainMembership> Memberships =
				new Dictionary<int, DomainMembership>();

			public bool Closing;
		}

		private readonly int universeId;

		private readonly Dictionary<UniverseEntityRef, CanonicalRecord> canonicalEntities =
			new Dictionary<UniverseEntityRef, CanonicalRecord>();

		private readonly Dictionary<int, IEntityManager> domains =
			new Dictionary<int, IEntityManager>();

		private readonly Dictionary<Type, int> componentOwners =
			new Dictionary<Type, int>();

		private readonly Dictionary<(UniverseEntityRef, int), long> attachOperationLedger =
			new Dictionary<(UniverseEntityRef, int), long>();

		private readonly Dictionary<long, int> canonicalGenerations =
			new Dictionary<long, int>();

		private readonly Stack<long> canonicalFreeSlots = new Stack<long>();

		private long nextCanonicalId;

		private long nextMembershipToken;

		private bool disposed;

		/// <summary>
		/// The issuing universe id. Positive; references carrying any other
		/// universe id never resolve in this universe.
		/// </summary>
		public int UniverseId => universeId;

		/// <summary>
		/// Creates a universe issuing canonical references under
		/// <paramref name="universeId"/>. The id must be positive.
		/// <paramref name="structuralCommandsPerDrain"/> is the maximum number
		/// of queued structural commands one
		/// <see cref="DrainStructuralCommands"/> call processes; it must be
		/// positive. Commands left beyond the budget stay queued in FIFO order
		/// for the next drain — overflow never drops or rejects a command by
		/// itself.
		/// </summary>
		public EntityUniverse(int universeId, int structuralCommandsPerDrain = 64)
		{
			if (universeId <= 0)
				throw new ArgumentException(
					$"Universe id must be positive; received {universeId}.",
					nameof(universeId));

			if (structuralCommandsPerDrain <= 0)
				throw new ArgumentException(
					$"The structural command catch-up budget must be positive; received {structuralCommandsPerDrain}.",
					nameof(structuralCommandsPerDrain));

			this.universeId = universeId;
			this.structuralCommandsPerDrain = structuralCommandsPerDrain;
		}

		/// <summary>
		/// Registers a domain: a logical simulation, presentation, audio, or
		/// network role backed by one entity manager. Registering the same
		/// domain id with the same manager again is idempotent; registering it
		/// with a different manager fails. A null manager is a programmer
		/// error and throws.
		/// </summary>
		public bool TryRegisterDomain(int domainId, IEntityManager manager)
		{
			if (manager == null)
				throw new ArgumentNullException(nameof(manager));

			if (disposed)
				return false;

			if (domains.TryGetValue(domainId, out var existing))
				return ReferenceEquals(existing, manager);

			domains[domainId] = manager;
			return true;
		}

		/// <summary>
		/// Registers the one owning domain for a mutable component type
		/// (one owning domain per type). Registering a type already owned by
		/// the same domain is idempotent; registering it under a different
		/// domain — a conflicting ownership claim — fails. Register the owning
		/// domain before the type is first materialized through a canonical
		/// spawn. An unknown domain is a programmer error and throws.
		/// </summary>
		public bool TryRegisterComponentOwnership(Type componentType, int domainId)
		{
			if (componentType == null)
				throw new ArgumentNullException(nameof(componentType));

			if (disposed)
				return false;

			RequireDomain(domainId);

			// A component type projected one-way into a domain is a projection
			// copy there, never an authoritative mutable component: the target
			// domain can never become its owning domain.
			if (projectedComponents.TryGetValue(componentType, out var projection)
				&& projection.TargetDomainId == domainId)
				return false;

			if (componentOwners.TryGetValue(componentType, out var owner))
				return owner == domainId;

			componentOwners[componentType] = domainId;
			return true;
		}

		/// <summary>
		/// The domain registered as owning a component type, or false when
		/// the type has no registered owner.
		/// </summary>
		public bool TryGetComponentOwner(Type componentType, out int domainId)
		{
			domainId = 0;

			if (componentType == null)
				throw new ArgumentNullException(nameof(componentType));

			if (disposed)
				return false;

			return componentOwners.TryGetValue(componentType, out domainId);
		}

		/// <summary>
		/// Spawns a canonical entity with an eager primary membership in
		/// <paramref name="primaryDomainId"/>, then commits the canonical
		/// record. Universe policies applied before the domain spawn:
		/// a VisualOnly scope is rejected (a canonical spawn creates an eager
		/// authority membership; presentation-layer-only content enters through
		/// projections and secondary memberships, not canonical spawns); a
		/// world-qualified request (a positive <see cref="SpawnRequest.WorldId"/>)
		/// must name the primary domain's world, so routing is never silently
		/// redirected; and every override component type must be registered and
		/// owned by the primary domain. The retained scope is queryable through
		/// <see cref="TryGetCanonicalEntityScope"/>.
		///
		/// Failure honesty: an ordinary failure returns false with a
		/// <see cref="SpawnError"/> — universe-level rejections report the
		/// validation stage, and domain pipeline failures propagate the
		/// manager's stage and reason. No partial canonical entity exists after
		/// a failed spawn. An unknown domain is a programmer error and throws.
		/// </summary>
		public bool TrySpawnCanonical(
			SpawnRequest request,
			int primaryDomainId,
			out UniverseEntityRef entity,
			out SpawnError error)
		{
			if (request == null)
				throw new ArgumentNullException(nameof(request));

			entity = UniverseEntityRef.None;

			if (disposed)
			{
				error = new SpawnError(ESpawnStage.VALIDATION, "The universe is disposed.");
				return false;
			}

			var manager = RequireDomain(primaryDomainId);

			if (request.Scope == EEntityScope.VISUAL_ONLY)
			{
				error = new SpawnError(
					ESpawnStage.VALIDATION,
					$"A canonical spawn cannot carry the VisualOnly scope: the primary " +
					$"membership is an eager authority membership, and presentation-" +
					$"layer-only entities enter through projections and secondary " +
					$"memberships.");
				return false;
			}

			if (request.WorldId != -1 && request.WorldId != manager.WorldId)
			{
				error = new SpawnError(
					ESpawnStage.VALIDATION,
					$"The spawn request names world {request.WorldId}, but the primary " +
					$"domain {primaryDomainId} is backed by world {manager.WorldId}; " +
					$"routing is never silently redirected. Use -1 to route to the " +
					$"declared domain's world.");
				return false;
			}

			foreach (var componentOverride in request.Overrides ?? Array.Empty<ComponentOverride>())
			{
				if (!componentOwners.TryGetValue(componentOverride.ComponentType, out var owner))
				{
					error = new SpawnError(
						ESpawnStage.VALIDATION,
						$"Component type '{componentOverride.ComponentType.Name}' has no " +
						$"registered owning domain; register the ownership before the " +
						$"type is first materialized.");
					return false;
				}

				if (owner != primaryDomainId)
				{
					error = new SpawnError(
						ESpawnStage.VALIDATION,
						$"Component type '{componentOverride.ComponentType.Name}' is owned " +
						$"by domain {owner}, not by the primary domain {primaryDomainId}.");
					return false;
				}
			}

			IEntityDescriptor descriptor;

			if (!manager.TrySpawn(request, out descriptor, out error))
				return false;

			entity = AllocateCanonicalRef();

			var record = new CanonicalRecord
			{
				Ref = entity,
				Scope = request.Scope,
				PrimaryDomainId = primaryDomainId
			};

			record.Memberships[primaryDomainId] = new DomainMembership(
				entity, primaryDomainId, descriptor.Ref, EDomainMembershipState.ACTIVE,
				nextMembershipToken++);

			canonicalEntities[entity] = record;
			error = SpawnError.None;
			return true;
		}

		/// <summary>
		/// Resolves the live domain entity of a canonical entity in
		/// <paramref name="domainId"/>. Validates the full canonical reference
		/// (universe, slot id, and generation) and the membership, then queries
		/// the domain manager for backend-truth liveness of the full recorded
		/// domain reference — a natively destroyed or recycled domain entity
		/// fails. Ordinary stale, foreign, or membership-less references fail
		/// with false; the out descriptor is set only on success. An unknown
		/// domain is a programmer error and throws.
		/// </summary>
		public bool TryResolveLive(
			UniverseEntityRef entity,
			int domainId,
			out IEntityDescriptor descriptor)
		{
			descriptor = null;

			if (disposed)
				return false;

			var manager = RequireDomain(domainId);

			if (!TryGetRecord(entity, out var record) || record.Closing)
				return false;

			if (!record.Memberships.TryGetValue(domainId, out var membership)
				|| membership.State != EDomainMembershipState.ACTIVE)
				return false;

			return manager.TryGetEntity(membership.DomainRef, out descriptor);
		}

		/// <summary>
		/// The membership record of a canonical entity in
		/// <paramref name="domainId"/>: the full domain reference, the state,
		/// and the operation token. An unknown domain is a programmer error
		/// and throws; an ordinary stale or membership-less reference fails
		/// with false.
		/// </summary>
		public bool TryGetMembership(
			UniverseEntityRef entity,
			int domainId,
			out DomainMembership membership)
		{
			membership = default;

			if (disposed)
				return false;

			RequireDomain(domainId);

			if (!TryGetRecord(entity, out var record))
				return false;

			return record.Memberships.TryGetValue(domainId, out membership);
		}

		/// <summary>
		/// True when the canonical entity holds an Active membership in
		/// <paramref name="domainId"/>. An unknown domain is a programmer
		/// error and throws.
		/// </summary>
		public bool HasMembership(UniverseEntityRef entity, int domainId)
		{
			if (disposed)
				return false;

			RequireDomain(domainId);

			if (!TryGetRecord(entity, out var record))
				return false;

			return record.Memberships.TryGetValue(domainId, out var membership)
				&& membership.State == EDomainMembershipState.ACTIVE;
		}

		/// <summary>
		/// Registration-only query: the universe holds a canonical record for
		/// the exact full reference, regardless of domain liveness. A retired
		/// or foreign reference never matches.
		/// </summary>
		public bool IsCanonicalRegistered(UniverseEntityRef entity)
		{
			if (disposed)
				return false;

			return TryGetRecord(entity, out _);
		}

		/// <summary>
		/// Liveness query: the canonical record exists, is not tombstoned, its
		/// primary membership is Active, and the primary domain manager
		/// reports the recorded primary domain reference live.
		/// </summary>
		public bool IsCanonicalAlive(UniverseEntityRef entity)
		{
			if (disposed)
				return false;

			if (!TryGetRecord(entity, out var record) || record.Closing)
				return false;

			if (!record.Memberships.TryGetValue(record.PrimaryDomainId, out var primary)
				|| primary.State != EDomainMembershipState.ACTIVE)
				return false;

			return domains[record.PrimaryDomainId].HasEntity(primary.DomainRef);
		}

		/// <summary>
		/// The scope retained at canonical spawn for a registered reference;
		/// false for an ordinary stale or foreign reference.
		/// </summary>
		public bool TryGetCanonicalEntityScope(UniverseEntityRef entity, out EEntityScope scope)
		{
			scope = default;

			if (disposed)
				return false;

			if (!TryGetRecord(entity, out var record))
				return false;

			scope = record.Scope;
			return true;
		}

		/// <summary>
		/// Registration-only enumeration of the canonical references the
		/// universe currently holds — the same registration semantics as the
		/// entity managers' all-reference queries: live records only (a
		/// despawned record is removed in the same operation), and enumeration
		/// is valid between operations on the calling thread, never while
		/// structural operations mutate the universe.
		/// </summary>
		public IEnumerable<UniverseEntityRef> CanonicalEntities => canonicalEntities.Keys;

		/// <summary>
		/// Attaches an explicit secondary membership in
		/// <paramref name="domainId"/>: the canonical entity must be alive,
		/// the domain must not already hold a membership (a duplicate attach
		/// never creates a second domain entity), and the domain spawn runs
		/// before the membership commits — a failed domain spawn leaves no
		/// membership and no partial state. An unknown domain is a programmer
		/// error and throws.
		/// </summary>
		public bool TryAttachDomain(UniverseEntityRef entity, int domainId)
		{
			if (disposed)
				return false;

			RequireDomain(domainId);

			return TryAttachMembership(entity, domainId, operationId: null);
		}

		/// <summary>
		/// The shared attach implementation. Synchronous attaches carry no
		/// operation id and never touch the idempotency ledger; queued attach
		/// commands carry one and are idempotent for redelivery of the same
		/// operation while its membership is live (see
		/// <see cref="QueueAttachDomain"/>).
		/// </summary>
		private bool TryAttachMembership(UniverseEntityRef entity, int domainId, long? operationId)
		{
			if (!TryGetRecord(entity, out var record)
				|| record.Closing
				|| !IsCanonicalAlive(entity))
				return false;

			if (record.Memberships.TryGetValue(domainId, out var existing))
			{
				// Idempotent redelivery: the same attach operation that
				// created the current membership is a successful no-op while
				// that membership is live (Active); a duplicate against any
				// existing membership — including one being detached — is a
				// rejected duplicate and never creates a second domain
				// entity.
				return operationId.HasValue
					&& existing.State == EDomainMembershipState.ACTIVE
					&& attachOperationLedger.TryGetValue(OperationKey(entity, domainId), out long recorded)
					&& recorded == operationId.Value;
			}

			var manager = domains[domainId];

			IEntityDescriptor descriptor;

			if (!manager.TrySpawn(new SpawnRequest(), out descriptor, out _))
				return false;

			record.Memberships[domainId] = new DomainMembership(
				entity, domainId, descriptor.Ref, EDomainMembershipState.ACTIVE,
				nextMembershipToken++);

			if (operationId.HasValue)
				attachOperationLedger[OperationKey(entity, domainId)] = operationId.Value;

			return true;
		}

		/// <summary>
		/// Detaches a secondary membership: the membership stops resolving,
		/// the domain entity is despawned through its domain manager with the
		/// full recorded reference, and the membership record is removed; the
		/// canonical entity stays alive. Detaching the primary domain fails —
		/// primary removal is a canonical despawn or a later explicit authority
		/// transfer, never an isolated detach. The domain despawn is
		/// best-effort: when the recorded reference no longer resolves (the
		/// domain entity was destroyed or reconciled through its manager), no
		/// live entity exists under that reference and the membership is still
		/// retired. An unknown domain is a programmer error and throws.
		/// </summary>
		public bool TryDetachDomain(UniverseEntityRef entity, int domainId)
		{
			if (disposed)
				return false;

			var manager = RequireDomain(domainId);

			if (!TryGetRecord(entity, out var record) || record.Closing)
				return false;

			if (domainId == record.PrimaryDomainId)
				return false;

			if (!record.Memberships.TryGetValue(domainId, out var membership))
				return false;

			record.Memberships[domainId] = new DomainMembership(
				entity, domainId, membership.DomainRef,
				EDomainMembershipState.DETACHING, membership.OperationToken);

			manager.TryDespawn(membership.DomainRef);

			record.Memberships.Remove(domainId);
			attachOperationLedger.Remove(OperationKey(entity, domainId));
			return true;
		}

		/// <summary>
		/// Despawns a canonical entity and every membership with it. The
		/// documented ordering: the exact full reference is validated first
		/// (a stale, foreign, or retired reference fails with false and changes
		/// nothing); the record is then tombstoned so no membership resolves or
		/// accepts operations; all membership records are removed; each domain
		/// entity is despawned through its domain manager with the full
		/// recorded reference (best-effort reconciliation — a reference that no
		/// longer resolves names no live entity), and every registered bridge
		/// projection of those domain entities is removed through the
		/// registered projection path; and finally the canonical slot is
		/// retired with a generation bump and recycled, so the stale reference
		/// can never touch a replacement. Idempotent by reference: a repeated
		/// despawn of a retired reference is an honest false, not a second
		/// destruction.
		/// </summary>
		public bool TryDespawnCanonical(UniverseEntityRef entity)
		{
			if (disposed)
				return false;

			if (!TryGetRecord(entity, out var record) || record.Closing)
				return false;

			record.Closing = true;

			var memberships = new List<DomainMembership>(record.Memberships.Values);
			record.Memberships.Clear();

			foreach (var membership in memberships)
			{
				if (domains.TryGetValue(membership.DomainId, out var manager))
					manager.TryDespawn(membership.DomainRef);

				attachOperationLedger.Remove(OperationKey(entity, membership.DomainId));
				RemoveBridgeProjections(membership);
			}

			canonicalGenerations[entity.Id]++;
			canonicalFreeSlots.Push(entity.Id);
			canonicalEntities.Remove(entity);
			return true;
		}

		/// <summary>
		/// Disposes the universe: every query and structural operation fails
		/// afterwards and the structural command queue and the relation state
		/// are cleared. Registered domain managers are owned by the caller and
		/// are not disposed here.
		/// </summary>
		public void Dispose()
		{
			if (disposed)
				return;

			disposed = true;
			canonicalEntities.Clear();
			domains.Clear();
			componentOwners.Clear();
			attachOperationLedger.Clear();
			structuralCommands.Clear();
			registeredBridgeProjections.Clear();
			projectedComponents.Clear();
			scheduledOperations.Clear();
			relationNodes.Clear();
		}

		private static (UniverseEntityRef, int) OperationKey(UniverseEntityRef entity, int domainId)
		{
			return (entity, domainId);
		}

		private IEntityManager RequireDomain(int domainId)
		{
			if (domains.TryGetValue(domainId, out var manager))
				return manager;

			throw new InvalidOperationException(
				$"Domain {domainId} is not registered with universe {universeId}.");
		}

		private bool TryGetRecord(UniverseEntityRef entity, out CanonicalRecord record)
		{
			record = null;

			return entity.IsValid
				&& entity.UniverseId == universeId
				&& canonicalEntities.TryGetValue(entity, out record);
		}

		private UniverseEntityRef AllocateCanonicalRef()
		{
			long id;
			int generation;

			if (canonicalFreeSlots.Count > 0)
			{
				id = canonicalFreeSlots.Pop();
				generation = canonicalGenerations.TryGetValue(id, out int current)
					? current
					: 0;
			}
			else
			{
				id = nextCanonicalId++;
				generation = 0;
				canonicalGenerations[id] = 0;
			}

			return new UniverseEntityRef(id, generation, universeId);
		}
	}
}