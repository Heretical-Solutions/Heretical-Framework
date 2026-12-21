using System;
using System.Collections.Generic;
using HereticalSolutions.Entities.Universe;
using HereticalSolutions.Networking.LiteEntitySystem;
using LiteEntitySystem;

namespace HereticalSolutions.Networking.Relevance
{
	/// <summary>
	/// The default relevance enforcement engine: evaluates a consumer
	/// <see cref="IRelevancePolicy"/> per (player, entity) pair on the
	/// replication tick and enforces the resulting tiers through the
	/// LiteEntitySystem adapter's available levers — per-player interest
	/// (sync-group field visibility), replicated-field update throttling, and
	/// network existence (spawn/destroy). The engine composes the adapter; it
	/// never modifies it, and replication-library types stay confined to this
	/// package.
	/// <para>
	/// Relevance is the consumer's concern: the engine carries no position or
	/// spatial assumptions. A game supplies distance, occlusion, faction, or
	/// importance through its own policy and maps tiers to levers through
	/// <see cref="RelevanceTierRule"/>.
	/// </para>
	/// <para>
	/// Enforcement runs on a declared tick cadence: the consumer calls
	/// <see cref="Evaluate"/> from the replication tick phase it composes (the
	/// recommended phase is before the universe tick so tier changes take
	/// effect before the publication phase drains change records). The engine
	/// is single-threaded and tick-aligned; it invents no parallel scheduling.
	/// </para>
	/// </summary>
	public sealed class RelevanceService
	{
		private readonly ServerEntityManager entityManager;
		private readonly LesServerReplicationAdapter replication;
		private readonly LesInterestManager interest;
		private readonly IRelevancePolicy policy;
		private readonly Dictionary<int, RelevanceTierRule> rules = new Dictionary<int, RelevanceTierRule>();
		private readonly Dictionary<Type, Action<EntityChangeRecord, UniverseEntityRef, EntityLogic>> throttledHandlers = new Dictionary<Type, Action<EntityChangeRecord, UniverseEntityRef, EntityLogic>>();

		private readonly List<NetPlayer> trackedPlayers = new List<NetPlayer>();
		private readonly Dictionary<UniverseEntityRef, TrackedEntity> trackedEntities = new Dictionary<UniverseEntityRef, TrackedEntity>();

		/// <summary>
		/// Raised after the engine enforces a tier change for one (player,
		/// entity) pair, carrying the pair and the tier transition.
		/// </summary>
		public event Action<RelevanceChange> TierChanged;

		/// <summary>
		/// Creates the relevance enforcement engine.
		/// </summary>
		/// <param name="entityManager">The server entity manager whose tick drives evaluation and whose player set the engine probes for liveness.</param>
		/// <param name="replication">The server replication adapter the engine composes for interest, change-handler throttling, and existence.</param>
		/// <param name="interest">The per-player interest registry the engine drives for sync-group field visibility.</param>
		/// <param name="policy">The consumer relevance policy — the single relevance decision point.</param>
		/// <param name="rules">The tier-to-lever mappings; every tier the policy can return must have a rule, and tier values must be unique.</param>
		/// <exception cref="ArgumentNullException">A required composition seam or the policy is null.</exception>
		/// <exception cref="ArgumentException">A tier value appears in more than one rule.</exception>
		public RelevanceService(
			ServerEntityManager entityManager,
			LesServerReplicationAdapter replication,
			LesInterestManager interest,
			IRelevancePolicy policy,
			IEnumerable<RelevanceTierRule> rules)
		{
			this.entityManager = entityManager ?? throw new ArgumentNullException(nameof(entityManager));
			this.replication = replication ?? throw new ArgumentNullException(nameof(replication));
			this.interest = interest ?? throw new ArgumentNullException(nameof(interest));
			this.policy = policy ?? throw new ArgumentNullException(nameof(policy));
			if (rules == null)
			{
				throw new ArgumentNullException(nameof(rules));
			}

			foreach (RelevanceTierRule rule in rules)
			{
				if (this.rules.ContainsKey(rule.Tier))
				{
					throw new ArgumentException("Duplicate tier rule for tier " + rule.Tier + ".", nameof(rules));
				}

				this.rules[rule.Tier] = rule;
			}
		}

		/// <summary>
		/// Tracks a replication player for relevance evaluation. The engine
		/// probes the player's liveness each evaluation and drops it (clearing
		/// its interest and tier records) once the server no longer knows it.
		/// </summary>
		/// <param name="player">The player to track, or null.</param>
		/// <returns>False when the player is null; otherwise true (idempotent).</returns>
		public bool TryTrackPlayer(NetPlayer player)
		{
			if (player == null)
			{
				return false;
			}

			if (!trackedPlayers.Contains(player))
			{
				trackedPlayers.Add(player);
			}

			return true;
		}

		/// <summary>
		/// Tracks a bound canonical entity for relevance enforcement. The
		/// entity must already have a network binding.
		/// </summary>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <param name="recreate">
		/// Optional factory the engine calls to re-create the network entity
		/// when its relevance crosses back above the existence threshold; a
		/// null factory leaves a destroyed entity absent until the consumer
		/// re-binds it.
		/// </param>
		/// <returns>False when the entity has no network binding; otherwise true.</returns>
		public bool TryTrack(UniverseEntityRef canonical, Func<UniverseEntityRef, EntityLogic> recreate = null)
		{
			if (!replication.IdentityMap.TryGetKey(canonical, out _))
			{
				return false;
			}

			if (trackedEntities.TryGetValue(canonical, out TrackedEntity existing))
			{
				if (recreate != null)
				{
					existing.Recreate = recreate;
				}

				return true;
			}

			trackedEntities[canonical] = new TrackedEntity { Exists = true, Recreate = recreate };
			return true;
		}

		/// <summary>
		/// Stops enforcing relevance for a canonical entity and clears its
		/// interest, tier, and pending-publish records. Call this when an
		/// entity is despawned or unbound outside the engine.
		/// </summary>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <returns>False when the entity was not tracked; otherwise true.</returns>
		public bool Untrack(UniverseEntityRef canonical)
		{
			if (!trackedEntities.TryGetValue(canonical, out TrackedEntity tracked))
			{
				return false;
			}

			trackedEntities.Remove(canonical);
			foreach (NetPlayer player in trackedPlayers)
			{
				interest.SetInterest(player, canonical, false);
			}

			return true;
		}

		/// <summary>
		/// Returns the tier the engine currently enforces for one
		/// (player, entity) pair. False when either side is untracked or the
		/// pair's last evaluation was rejected (an unmapped tier).
		/// </summary>
		/// <param name="player">The player.</param>
		/// <param name="canonical">The canonical entity reference.</param>
		/// <param name="tier">The enforced tier, when present.</param>
		/// <returns>True when an enforced tier exists.</returns>
		public bool TryGetTier(NetPlayer player, UniverseEntityRef canonical, out RelevanceTier tier)
		{
			tier = default;
			if (player == null)
			{
				return false;
			}

			if (!trackedEntities.TryGetValue(canonical, out TrackedEntity tracked))
			{
				return false;
			}

			return tracked.Tiers.TryGetValue(player, out tier);
		}

		/// <summary>
		/// Registers a consumer change handler for a component type through
		/// the engine, so its replicated-field writes are subject to the
		/// relevance update-interval throttle for tracked entities. Handlers
		/// registered directly on the adapter (not through the engine) are
		/// never throttled.
		/// </summary>
		/// <typeparam name="TComponent">The component type the handler publishes.</typeparam>
		/// <param name="handler">The consumer handler that writes replicated fields from authoritative state.</param>
		/// <exception cref="ArgumentNullException">The handler is null.</exception>
		public void RegisterChangeHandler<TComponent>(Action<EntityChangeRecord, UniverseEntityRef, EntityLogic> handler)
		{
			if (handler == null)
			{
				throw new ArgumentNullException(nameof(handler));
			}

			throttledHandlers[typeof(TComponent)] = handler;
			replication.RegisterChangeHandler<TComponent>(
				(record, canonical, networkEntity) => DispatchThrottled(record, canonical, networkEntity, handler));
		}

		/// <summary>
		/// Runs one relevance evaluation on the current replication tick:
		/// probes player liveness, evaluates the policy per tracked
		/// (player, entity) pair, enforces tier changes through the levers,
		/// and flushes any throttled publish that is now due.
		/// </summary>
		public void Evaluate()
		{
			for (int i = trackedPlayers.Count - 1; i >= 0; i--)
			{
				NetPlayer player = trackedPlayers[i];
				if (entityManager.GetPlayer(player.Id) != player)
				{
					trackedPlayers.RemoveAt(i);
					interest.RemovePlayerInterest(player);
					foreach (TrackedEntity tracked in trackedEntities.Values)
					{
						tracked.Tiers.Remove(player);
					}
				}
			}

			int tick = entityManager.Tick;
			List<UniverseEntityRef> entities = new List<UniverseEntityRef>(trackedEntities.Keys);
			foreach (UniverseEntityRef canonical in entities)
			{
				if (!trackedEntities.TryGetValue(canonical, out TrackedEntity tracked))
				{
					continue;
				}

				foreach (NetPlayer player in trackedPlayers)
				{
					EvaluatePair(tracked, player, canonical, tick);
				}

				RecomputeAggregate(tracked);
				EnforceExistence(tracked, canonical);
				FlushPending(tracked, canonical);
			}
		}

		private void EvaluatePair(TrackedEntity tracked, NetPlayer player, UniverseEntityRef canonical, int tick)
		{
			RelevanceContext context = new RelevanceContext(player.Id, canonical, tick);
			RelevanceTier tier = policy.Evaluate(context);
			if (!rules.TryGetValue(tier.Value, out RelevanceTierRule rule))
			{
				return;
			}

			RelevanceTier previous;
			bool hadPrevious = tracked.Tiers.TryGetValue(player, out previous);
			if (hadPrevious && previous == tier)
			{
				return;
			}

			tracked.Tiers[player] = tier;
			interest.SetInterest(player, canonical, rule.Visible);
			TierChanged?.Invoke(new RelevanceChange(player.Id, canonical, previous, tier, hadPrevious));
		}

		private void RecomputeAggregate(TrackedEntity tracked)
		{
			RelevanceTier? best = null;
			foreach (KeyValuePair<NetPlayer, RelevanceTier> entry in tracked.Tiers)
			{
				if (!best.HasValue || entry.Value.Value > best.Value.Value)
				{
					best = entry.Value;
				}
			}

			if (!best.HasValue)
			{
				tracked.CurrentIntervalTicks = 1;
				tracked.CurrentExists = tracked.Exists;
			}
			else
			{
				RelevanceTierRule rule = rules[best.Value.Value];
				tracked.CurrentIntervalTicks = rule.UpdateIntervalTicks;
				tracked.CurrentExists = rule.Exists;
			}
		}

		private void EnforceExistence(TrackedEntity tracked, UniverseEntityRef canonical)
		{
			if (!tracked.CurrentExists && tracked.Exists)
			{
				replication.RemoveNetworkEntity(canonical);
				tracked.Exists = false;
				tracked.PendingRecords.Clear();
				tracked.HasPublished = false;
				tracked.LastPublishTick = 0;
			}
			else if (tracked.CurrentExists && !tracked.Exists && tracked.Recreate != null)
			{
				EntityLogic created = tracked.Recreate(canonical);
				if (created != null)
				{
					tracked.Exists = true;
					tracked.PendingRecords.Clear();
					tracked.HasPublished = false;
					tracked.LastPublishTick = 0;
					ReassertInterest(tracked, canonical);
				}
			}
		}

		private void ReassertInterest(TrackedEntity tracked, UniverseEntityRef canonical)
		{
			foreach (KeyValuePair<NetPlayer, RelevanceTier> entry in tracked.Tiers)
			{
				if (rules.TryGetValue(entry.Value.Value, out RelevanceTierRule rule))
				{
					interest.SetInterest(entry.Key, canonical, rule.Visible);
				}
			}
		}

		private bool IsThrottled(TrackedEntity tracked)
		{
			return tracked.CurrentIntervalTicks > 1;
		}

		private bool PublishAllowed(TrackedEntity tracked, ushort tick)
		{
			if (!tracked.HasPublished)
			{
				return true;
			}

			return Utils.SequenceDiff(tick, tracked.LastPublishTick) >= tracked.CurrentIntervalTicks;
		}

		private void DispatchThrottled(
			EntityChangeRecord record,
			UniverseEntityRef canonical,
			EntityLogic networkEntity,
			Action<EntityChangeRecord, UniverseEntityRef, EntityLogic> handler)
		{
			if (!trackedEntities.TryGetValue(canonical, out TrackedEntity tracked) || !IsThrottled(tracked))
			{
				handler(record, canonical, networkEntity);
				return;
			}

			ushort tick = entityManager.Tick;
			if (!PublishAllowed(tracked, tick))
			{
				tracked.PendingRecords[record.ComponentType] = record;
				return;
			}

			tracked.HasPublished = true;
			tracked.LastPublishTick = tick;
			handler(record, canonical, networkEntity);
		}

		private void FlushPending(TrackedEntity tracked, UniverseEntityRef canonical)
		{
			if (tracked.PendingRecords.Count == 0)
			{
				return;
			}

			if (!replication.IdentityMap.TryGetKey(canonical, out LesNetworkEntityKey key))
			{
				return;
			}

			if (!replication.TryGetNetworkEntity(key, out EntityLogic networkEntity))
			{
				return;
			}

			ushort tick = entityManager.Tick;
			if (!PublishAllowed(tracked, tick))
			{
				return;
			}

			tracked.HasPublished = true;
			tracked.LastPublishTick = tick;
			List<Type> types = new List<Type>(tracked.PendingRecords.Keys);
			foreach (Type type in types)
			{
				EntityChangeRecord record = tracked.PendingRecords[type];
				if (throttledHandlers.TryGetValue(type, out Action<EntityChangeRecord, UniverseEntityRef, EntityLogic> handler))
				{
					handler(record, canonical, networkEntity);
				}
			}

			tracked.PendingRecords.Clear();
		}

		private sealed class TrackedEntity
		{
			public readonly Dictionary<NetPlayer, RelevanceTier> Tiers = new Dictionary<NetPlayer, RelevanceTier>();
			public Func<UniverseEntityRef, EntityLogic> Recreate;
			public bool Exists;
			public bool CurrentExists;
			public int CurrentIntervalTicks = 1;
			public readonly Dictionary<Type, EntityChangeRecord> PendingRecords = new Dictionary<Type, EntityChangeRecord>();
			public bool HasPublished;
			public ushort LastPublishTick;
		}
	}
}