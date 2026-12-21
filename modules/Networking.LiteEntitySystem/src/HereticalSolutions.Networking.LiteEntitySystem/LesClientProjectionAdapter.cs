using System;
using System.Collections.Generic;
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// Client projection adapter: subscribes to the replication library's network
	/// object lifecycle for declared types and projects each constructed object into
	/// the projection domain through the universe's spawn pipeline (prototype
	/// resolution against the client-side allow-list registry, then canonical spawn),
	/// and each destroyed object back out through the universe's despawn pipeline.
	/// Projection writes of replicated values are the consumer's schema: the
	/// consumer's field-change handlers read replicated values and write projection
	/// components, resolving the projection entity through this adapter. Objects
	/// whose replicated prototype key is not in the registry are rejected (counted,
	/// never partially spawned); recycled network identities fail to resolve against
	/// the identity map, so stale callbacks cannot despawn fresh projections.
	/// </summary>
	public sealed class LesClientProjectionAdapter
	{
		private readonly ClientEntityManager entityManager;
		private readonly EntityUniverse universe;
		private readonly LesNetworkIdentityMap identityMap;
		private readonly int projectionDomainId;
		private readonly Dictionary<int, PrototypeRef> prototypeRegistry =
			new Dictionary<int, PrototypeRef>();

		private int unknownPrototypeRejections;
		private int spawnFailures;
		private ushort lastInputProducedTick;
		private bool hasProducedInput;

		/// <summary>
		/// Creates a client projection adapter.
		/// </summary>
		/// <param name="entityManager">The replication library's client manager.</param>
		/// <param name="universe">The client-side entity universe.</param>
		/// <param name="projectionDomainId">
		/// The positive domain id projections spawn into.
		/// </param>
		/// <param name="identityMap">The session-scoped identity map.</param>
		/// <exception cref="ArgumentNullException">Any reference argument is null.</exception>
		/// <exception cref="ArgumentOutOfRangeException">
		/// The projection domain id is not positive.
		/// </exception>
		public LesClientProjectionAdapter(
			ClientEntityManager entityManager,
			EntityUniverse universe,
			int projectionDomainId,
			LesNetworkIdentityMap identityMap)
		{
			this.entityManager = entityManager ?? throw new ArgumentNullException(nameof(entityManager));
			this.universe = universe ?? throw new ArgumentNullException(nameof(universe));
			this.identityMap = identityMap ?? throw new ArgumentNullException(nameof(identityMap));

			if (projectionDomainId <= 0)
				throw new ArgumentOutOfRangeException(nameof(projectionDomainId));

			this.projectionDomainId = projectionDomainId;
		}

		/// <summary>The session-scoped identity map this adapter binds through.</summary>
		public LesNetworkIdentityMap IdentityMap => identityMap;

		/// <summary>
		/// Diagnostic count of constructed objects rejected because their replicated
		/// prototype key is not in the client-side registry.
		/// </summary>
		public int UnknownPrototypeRejections => unknownPrototypeRejections;

		/// <summary>
		/// Diagnostic count of constructed objects whose prototype resolved but whose
		/// canonical spawn through the universe failed.
		/// </summary>
		public int SpawnFailures => spawnFailures;

		/// <summary>
		/// The replication manager's current update mode. During deterministic
		/// rollback replay the mode is <see cref="UpdateMode.PredictionRollback"/>;
		/// consumers read it from entity update callbacks to gate projection writes
		/// and one-shot effects while the manager rolls predicted state back.
		/// </summary>
		public UpdateMode UpdateMode => entityManager.UpdateMode;

		/// <summary>
		/// True while the client is inside a rollback or replay window (the
		/// replication manager's prediction rollback state).
		/// </summary>
		public bool InRollBackState => entityManager.InRollBackState;

		/// <summary>True while the client simulates in normal (non-rollback) mode.</summary>
		public bool InNormalState => entityManager.InNormalState;

		/// <summary>The logic tick currently being simulated.</summary>
		public ushort SimulationTick => entityManager.Tick;

		/// <summary>The last server-acknowledged tick.</summary>
		public ushort ServerTick => entityManager.ServerTick;

		/// <summary>
		/// Records that the local controller's pending input was just produced.
		/// The consumer's input-production site calls this so the prediction
		/// boundary can distinguish freshly produced input from input the
		/// simulation runs on after the production window passed (the input is
		/// promoted to the simulated input on the next logic tick).
		/// </summary>
		public void NoteInputProduced()
		{
			lastInputProducedTick = entityManager.Tick;
			hasProducedInput = true;
		}

		/// <summary>
		/// The logic tick at which input was last produced, or 0 before any
		/// production was recorded. Meaningful only when <see cref="HasProducedInput"/>.
		/// </summary>
		public ushort LastInputProducedTick => lastInputProducedTick;

		/// <summary>True once input production has been recorded.</summary>
		public bool HasProducedInput => hasProducedInput;

		/// <summary>
		/// Wrap-safe tick distance from the last recorded input production to the
		/// tick currently being simulated: 0 when input was produced this tick,
		/// growing as simulation advances without new production. -1 before any
		/// production was recorded.
		/// </summary>
		public int InputAgeInTicks =>
			hasProducedInput ? (int)(ushort)(entityManager.Tick - lastInputProducedTick) : -1;

		/// <summary>
		/// Registers a replicated prototype key against the client-side allow-list
		/// registry. The replicated key travels with the network object; only keys
		/// registered here resolve to prototypes.
		/// </summary>
		/// <param name="key">The replicated prototype key.</param>
		/// <param name="prototype">The prototype the key resolves to.</param>
		/// <exception cref="ArgumentNullException">The prototype is invalid.</exception>
		public void RegisterPrototype(int key, PrototypeRef prototype)
		{
			if (!prototype.IsValid)
				throw new ArgumentNullException(nameof(prototype));

			prototypeRegistry[key] = prototype;
		}

		/// <summary>
		/// Subscribes to the lifecycle of declared network object types and projects
		/// constructed objects into the projection domain. The constructed callback
		/// fires after the projection entity exists and is bound; the consumer's
		/// field-change schema (registered on the network object type itself) applies
		/// replicated values to projection components.
		/// </summary>
		/// <typeparam name="TNetworkEntity">The network object type.</typeparam>
		/// <param name="prototypeKeySelector">
		/// Extracts the replicated prototype key from a network object.
		/// </param>
		/// <param name="onConstructed">
		/// Optional callback after a successful projection spawn and bind.
		/// </param>
		/// <exception cref="ArgumentNullException">The selector is null.</exception>
		public void SubscribeToProjections<TNetworkEntity>(
			Func<TNetworkEntity, int> prototypeKeySelector,
			Action<TNetworkEntity, UniverseEntityRef> onConstructed = null)
			where TNetworkEntity : EntityLogic
		{
			if (prototypeKeySelector == null)
				throw new ArgumentNullException(nameof(prototypeKeySelector));

			var filter = entityManager.GetEntities<TNetworkEntity>();
			filter.SubscribeToConstructed(entity => Project(entity, prototypeKeySelector, onConstructed), false);
			filter.OnDestroyed += entity => Unproject(entity);
		}

		/// <summary>
		/// Subscribes to the lifecycle of declared predicted network object types
		/// and projects locally predicted objects into the projection domain.
		/// Server-confirmed recreations — objects the replication library recreated
		/// from a server entity through its predicted-entity path — are not
		/// re-projected: the consumer's recreated-entity hook reconciles them
		/// through <see cref="ReconcilePredictedRecreation"/> so the existing
		/// projection survives the predicted-to-server identity replacement.
		/// </summary>
		/// <typeparam name="TNetworkEntity">The predicted network object type.</typeparam>
		/// <param name="prototypeKeySelector">
		/// Extracts the replicated prototype key from a network object.
		/// </param>
		/// <param name="onConstructed">
		/// Optional callback after a successful projection spawn and bind of a
		/// locally predicted object.
		/// </param>
		/// <exception cref="ArgumentNullException">The selector is null.</exception>
		public void SubscribeToPredictedProjections<TNetworkEntity>(
			Func<TNetworkEntity, int> prototypeKeySelector,
			Action<TNetworkEntity, UniverseEntityRef> onConstructed = null)
			where TNetworkEntity : PredictableEntityLogic
		{
			if (prototypeKeySelector == null)
				throw new ArgumentNullException(nameof(prototypeKeySelector));

			var filter = entityManager.GetEntities<TNetworkEntity>();
			filter.SubscribeToConstructed(entity =>
			{
				if (entity.IsRecreated)
					return;

				Project(entity, prototypeKeySelector, onConstructed);
			}, false);
			filter.OnDestroyed += entity => Unproject(entity);
		}

		/// <summary>
		/// Reconciles a server-confirmed recreation of a predicted entity: the
		/// identity binding recorded for the local predicted object moves
		/// atomically to the recreated server object's key, keeping the same
		/// canonical and projection entities. Call from the consumer schema's
		/// recreated-entity hook with the recreated server object and the local
		/// predicted object the replication library supplied. A failed replacement
		/// restores the previous binding.
		/// </summary>
		/// <param name="recreatedEntity">The recreated server object.</param>
		/// <param name="localPredictedEntity">The local predicted object it replaces.</param>
		/// <returns>
		/// True when the binding moved (or was already consistent); false when an
		/// argument is null or destroyed, foreign to this manager, the predicted
		/// object has no live binding, or the replacement registration failed.
		/// </returns>
		public bool ReconcilePredictedRecreation(
			EntityLogic recreatedEntity,
			PredictableEntityLogic localPredictedEntity)
		{
			if (recreatedEntity == null || localPredictedEntity == null)
				return false;

			if (recreatedEntity.EntityManager != entityManager ||
				localPredictedEntity.EntityManager != entityManager)
				return false;

			if (recreatedEntity.IsDestroyed || localPredictedEntity.IsDestroyed)
				return false;

			var oldKey = new LesNetworkEntityKey(localPredictedEntity.Id, localPredictedEntity.Version);
			var newKey = new LesNetworkEntityKey(recreatedEntity.Id, recreatedEntity.Version);

			if (!identityMap.TryResolve(oldKey, out var identity))
				return false;

			if (oldKey.EntityId == newKey.EntityId && oldKey.Version == newKey.Version)
				return true;

			if (!identityMap.TryRemove(oldKey))
				return false;

			if (!identityMap.TryRegister(identity.Canonical, identity.DomainRef, newKey))
			{
				identityMap.TryRegister(identity.Canonical, identity.DomainRef, oldKey);
				return false;
			}

			return true;
		}

		/// <summary>
		/// Resolves the projection entity bound to a network object
		/// (the callback direction: network object to projection entity).
		/// </summary>
		/// <param name="networkEntity">The network object.</param>
		/// <param name="canonical">
		/// The bound canonical reference when resolution succeeds.
		/// </param>
		/// <returns>Whether the network object resolves to a live projection.</returns>
		public bool TryResolveCanonical(EntityLogic networkEntity, out UniverseEntityRef canonical)
		{
			canonical = default;
			if (networkEntity == null)
				return false;

			return identityMap.TryResolveCanonical(
				new LesNetworkEntityKey(networkEntity.Id, networkEntity.Version), out canonical);
		}

		/// <summary>
		/// Resolves the projection entity bound to a network entity key.
		/// </summary>
		/// <param name="key">The network entity key.</param>
		/// <param name="canonical">
		/// The bound canonical reference when resolution succeeds.
		/// </param>
		/// <returns>Whether the key resolves to a live projection.</returns>
		public bool TryResolveCanonical(LesNetworkEntityKey key, out UniverseEntityRef canonical)
			=> identityMap.TryResolveCanonical(key, out canonical);

		private void Project<TNetworkEntity>(
			TNetworkEntity entity,
			Func<TNetworkEntity, int> prototypeKeySelector,
			Action<TNetworkEntity, UniverseEntityRef> onConstructed)
			where TNetworkEntity : EntityLogic
		{
			var key = new LesNetworkEntityKey(entity.Id, entity.Version);
			if (identityMap.TryResolve(key, out _))
				return;

			if (!prototypeRegistry.TryGetValue(prototypeKeySelector(entity), out var prototype))
			{
				unknownPrototypeRejections++;
				return;
			}

			var request = new SpawnRequest().WithPrototype(prototype);
			if (!universe.TrySpawnCanonical(request, projectionDomainId, out var canonical, out _))
			{
				spawnFailures++;
				return;
			}

			if (!universe.TryGetMembership(canonical, projectionDomainId, out var membership) ||
				!identityMap.TryRegister(canonical, membership.DomainRef, key))
			{
				universe.TryDespawnCanonical(canonical);
				spawnFailures++;
				return;
			}

			onConstructed?.Invoke(entity, canonical);
		}

		private void Unproject(EntityLogic entity)
		{
			var key = new LesNetworkEntityKey(entity.Id, entity.Version);
			if (!identityMap.TryResolve(key, out var identity))
				return;

			identityMap.TryRemove(key);
			universe.TryDespawnCanonical(identity.Canonical);
		}
	}
}