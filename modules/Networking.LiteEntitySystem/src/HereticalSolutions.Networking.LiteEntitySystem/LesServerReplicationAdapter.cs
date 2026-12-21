using System;
using System.Collections.Generic;
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;
using LiteEntitySystem.Internal;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// Server publication adapter: binds canonical entities to replicated network
	/// objects, drives the replication library's entity lifecycle from the
	/// authoritative side, and routes drained change records to declared replication
	/// handlers at the publication phase. The adapter never mutates authoritative
	/// state itself — handlers write the replicated fields from authoritative values
	/// the consumer supplies. Entity lifecycle is explicit: the consumer spawns
	/// through the universe and binds through this adapter; change records for
	/// unbound entities are skipped, and records for unregistered component types
	/// are consumed without dispatch.
	/// </summary>
	public sealed class LesServerReplicationAdapter
	{
		private readonly ServerEntityManager entityManager;
		private readonly EntityUniverse universe;
		private readonly LesNetworkIdentityMap identityMap;
		private readonly int simulationDomainId;
		private readonly Dictionary<Type, Delegate> changeHandlers =
			new Dictionary<Type, Delegate>();

		private Action<EntityChangeRecord, UniverseEntityRef> entityRecordHandler;

		/// <summary>
		/// Creates a server publication adapter.
		/// </summary>
		/// <param name="entityManager">The replication library's server manager.</param>
		/// <param name="universe">The entity universe coordinating authoritative state.</param>
		/// <param name="simulationDomainId">
		/// The positive domain id whose membership carries authoritative state.
		/// </param>
		/// <param name="identityMap">The session-scoped identity map.</param>
		/// <exception cref="ArgumentNullException">Any reference argument is null.</exception>
		/// <exception cref="ArgumentOutOfRangeException">
		/// The simulation domain id is not positive.
		/// </exception>
		public LesServerReplicationAdapter(
			ServerEntityManager entityManager,
			EntityUniverse universe,
			int simulationDomainId,
			LesNetworkIdentityMap identityMap)
		{
			this.entityManager = entityManager ?? throw new ArgumentNullException(nameof(entityManager));
			this.universe = universe ?? throw new ArgumentNullException(nameof(universe));
			this.identityMap = identityMap ?? throw new ArgumentNullException(nameof(identityMap));

			if (simulationDomainId <= 0)
				throw new ArgumentOutOfRangeException(nameof(simulationDomainId));

			this.simulationDomainId = simulationDomainId;
		}

		/// <summary>The session-scoped identity map this adapter binds through.</summary>
		public LesNetworkIdentityMap IdentityMap => identityMap;

		/// <summary>
		/// Binds a canonical entity to an existing replicated network object. Fails
		/// when the canonical entity is not alive in the universe, has no active
		/// membership in the simulation domain, the network object is null, destroyed,
		/// or owned by another server manager, or the binding would duplicate an
		/// existing key, canonical reference, or domain reference.
		/// </summary>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <param name="networkEntity">The replicated network object.</param>
		/// <returns>Whether the binding succeeded.</returns>
		public bool TryBind(UniverseEntityRef canonical, EntityLogic networkEntity)
		{
			if (!TryResolveDomainRef(canonical, out var domainRef))
				return false;

			if (networkEntity == null || networkEntity.IsDestroyed || networkEntity.EntityManager != entityManager)
				return false;

			var key = new LesNetworkEntityKey(networkEntity.Id, networkEntity.Version);
			return identityMap.TryRegister(canonical, domainRef, key);
		}

		/// <summary>
		/// Removes the binding for a canonical entity (tombstone) without touching the
		/// network object. Use <see cref="RemoveNetworkEntity"/> to also destroy it.
		/// </summary>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <returns>Whether a binding was removed.</returns>
		public bool TryUnbind(UniverseEntityRef canonical)
		{
			if (!identityMap.TryGetKey(canonical, out var key))
				return false;

			return identityMap.TryRemove(key);
		}

		/// <summary>
		/// Creates a replicated network object for a canonical entity and binds it.
		/// The canonical entity must be alive in the universe with an active membership
		/// in the simulation domain; on any failure no network object is left behind.
		/// </summary>
		/// <typeparam name="TNetworkEntity">The replicated network object type.</typeparam>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <param name="init">
		/// Optional initialization invoked after construction, before the object is
		/// observable by change publication.
		/// </param>
		/// <returns>The bound network object, or null on failure.</returns>
		public TNetworkEntity AddNetworkEntity<TNetworkEntity>(
			UniverseEntityRef canonical,
			Action<TNetworkEntity> init = null)
			where TNetworkEntity : EntityLogic
		{
			if (!TryResolveDomainRef(canonical, out _))
				return null;

			var entity = entityManager.AddEntity(init);
			if (entity == null)
				return null;

			if (TryBind(canonical, entity))
				return entity;

			entity.Destroy();
			return null;
		}

		/// <summary>
		/// Removes the binding for a canonical entity and destroys its network object.
		/// The tombstone is removed before the destruction callbacks can observe the
		/// identity, so callbacks for the removed generation fail to resolve.
		/// </summary>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <returns>Whether a bound network object was destroyed.</returns>
		public bool RemoveNetworkEntity(UniverseEntityRef canonical)
		{
			if (!identityMap.TryGetKey(canonical, out var key))
				return false;

			identityMap.TryRemove(key);

			if (entityManager.TryGetEntityById<EntityLogic>(
					new EntitySharedReference(key.EntityId, key.Version), out var entity))
			{
				entity.Destroy();
				return true;
			}

			return true;
		}

		/// <summary>
		/// Resolves the canonical reference bound to a network entity key
		/// (the callback direction: network object to authoritative entity).
		/// </summary>
		/// <param name="key">The network entity key.</param>
		/// <param name="canonical">The bound canonical reference when resolution succeeds.</param>
		/// <returns>Whether the key resolves to a live binding.</returns>
		public bool TryResolveCanonical(LesNetworkEntityKey key, out UniverseEntityRef canonical)
			=> identityMap.TryResolveCanonical(key, out canonical);

		/// <summary>
		/// Resolves the live network object bound to a network entity key. The bound
		/// identity must resolve and the object must still exist on this server at the
		/// recorded slot version.
		/// </summary>
		/// <param name="key">The network entity key.</param>
		/// <param name="entity">The bound network object when resolution succeeds.</param>
		/// <returns>Whether the key resolves to a live network object.</returns>
		public bool TryGetNetworkEntity(LesNetworkEntityKey key, out EntityLogic entity)
		{
			if (!identityMap.TryResolveCanonical(key, out _))
			{
				entity = null;
				return false;
			}

			return entityManager.TryGetEntityById<EntityLogic>(
				new EntitySharedReference(key.EntityId, key.Version), out entity);
		}

		/// <summary>
		/// Registers a replication handler for changes of a component type. The handler
		/// receives the change record, the bound canonical reference, and the bound
		/// network object; it writes the replicated fields from authoritative values it
		/// reads itself. Records for unregistered component types are consumed without
		/// dispatch.
		/// </summary>
		/// <typeparam name="TComponent">The authoritative component type.</typeparam>
		/// <param name="handler">The replication handler.</param>
		/// <exception cref="ArgumentNullException">The handler is null.</exception>
		public void RegisterChangeHandler<TComponent>(
			Action<EntityChangeRecord, UniverseEntityRef, EntityLogic> handler)
		{
			if (handler == null)
				throw new ArgumentNullException(nameof(handler));

			changeHandlers[typeof(TComponent)] = handler;
		}

		/// <summary>
		/// Registers an optional handler for entity-level change records
		/// (spawn/despawn) of bound entities. Component-level records are never
		/// routed here.
		/// </summary>
		/// <param name="handler">The entity-level record handler, or null to clear.</param>
		public void RegisterEntityRecordHandler(Action<EntityChangeRecord, UniverseEntityRef> handler)
			=> entityRecordHandler = handler;

		/// <summary>
		/// Drains the change tracker and routes the drained records: entity-level
		/// records of bound entities go to the entity-level handler (when registered);
		/// component-level records of bound entities go to the handler registered for
		/// their component type. Records for unbound entities are skipped. Publication
		/// happens at the declared phase boundary — the caller invokes this after the
		/// universe's scheduled tick, before the replication library sends state.
		/// </summary>
		/// <param name="tracker">The change tracker to drain.</param>
		/// <exception cref="ArgumentNullException">The tracker is null.</exception>
		public void PublishChanges(EntityChangeTracker tracker)
		{
			if (tracker == null)
				throw new ArgumentNullException(nameof(tracker));

			var records = tracker.DrainChanges();
			for (int i = 0; i < records.Count; i++)
			{
				var record = records[i];
				if (!identityMap.TryResolveByDomainRef(record.Entity, out var identity))
					continue;

				if (record.IsStructural &&
					(record.Kind == EEntityChangeKind.EntitySpawned || record.Kind == EEntityChangeKind.EntityDespawned))
				{
					entityRecordHandler?.Invoke(record, identity.Canonical);
					continue;
				}

				if (changeHandlers.TryGetValue(record.ComponentType, out var handlerDelegate))
				{
					var typed = (Action<EntityChangeRecord, UniverseEntityRef, EntityLogic>)handlerDelegate;
					if (identityMap.TryGetKey(identity.Canonical, out var key) &&
						TryGetNetworkEntity(key, out var entity))
					{
						typed(record, identity.Canonical, entity);
					}
				}
			}
		}

		/// <summary>
		/// Toggles a visibility sync group for one player on a bound entity, applying
		/// the replication library's server-interest policy. The replication library's
		/// owner exemption applies: toggling a group for the entity's owner has no
		/// effect on that owner's visibility.
		/// </summary>
		/// <param name="player">The player whose visibility changes.</param>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <param name="group">The sync group to toggle.</param>
		/// <param name="enabled">Whether the group becomes visible to the player.</param>
		/// <exception cref="ArgumentNullException">The player is null.</exception>
		public void ToggleSyncGroup(
			NetPlayer player,
			UniverseEntityRef canonical,
			SyncGroup group,
			bool enabled)
		{
			if (player == null)
				throw new ArgumentNullException(nameof(player));

			if (!identityMap.TryGetKey(canonical, out var key))
				return;

			if (TryGetNetworkEntity(key, out var entity))
				entityManager.ToggleSyncGroup(player, entity, group, enabled);
		}

		private bool TryResolveDomainRef(UniverseEntityRef canonical, out EntityRef domainRef)
		{
			domainRef = default;
			if (!universe.IsCanonicalAlive(canonical))
				return false;

			if (!universe.TryGetMembership(canonical, simulationDomainId, out var membership))
				return false;

			if (membership.State != EDomainMembershipState.ACTIVE)
				return false;

			domainRef = membership.DomainRef;
			return true;
		}
	}
}