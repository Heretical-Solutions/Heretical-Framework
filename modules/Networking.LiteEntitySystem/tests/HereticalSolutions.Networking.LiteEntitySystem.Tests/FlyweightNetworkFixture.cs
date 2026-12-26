using System;

using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;
using HereticalSolutions.Entities.Prototypes;
using LiteEntitySystem;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// A small built-in intrinsic component for the static-catalog proof: the
	/// shared record content the flyweight binding references and the
	/// full-default baseline replicates.
	/// </summary>
	public struct FlyweightStatsComponent
	{
		public float Speed;
		public int Footwear;
		public int Armor;
	}

	/// <summary>
	/// The static-catalog network-proof harness: one LES server session and two
	/// real client sessions over loopback LiteNetLib transport, each side composed
	/// over its own entity universe. The server owns the intrinsic registry, the
	/// flyweight binding surface, the versioned public catalog, and the catalog
	/// publisher; each client owns its registry (shipped record content), its
	/// catalog sync (expected catalog + verification), and a flyweight projection
	/// that resolves a replicated binding's catalog alias into its exact local
	/// record and projects it. The harness proves the catalog-reference wire
	/// behaviour end to end over real transport.
	/// </summary>
	public sealed class FlyweightNetworkFixture : IDisposable
	{
		public const byte HeaderByte = 0x5C;
		public const int SimulationDomainId = 1;
		public const int ProjectionDomainId = 1;
		public const byte TickRate = 120;
		public const uint CatalogVersion = 7;
		public const string OwningDomain = "FlyweightProofDomain";
		public const string UnitPrototype = "unit";
		public const uint StatsComponentId = 1;

		public static readonly IntrinsicDefinitionId UnitDefinition = new IntrinsicDefinitionId("Unit.Orc.Grunt");
		public static readonly IntrinsicDefinitionId SecretDefinition = new IntrinsicDefinitionId("Unit.Secret.Hidden");

		private EntityTypesMap<FlyweightProofEntities> typesMap;

		// Server side.
		public LesServerSession Server;
		public EntityUniverse ServerUniverse;
		public ArchECSEntityManager SimulationWorld;
		public IntrinsicRegistry ServerRegistry;
		public FlyweightEntityAccess ServerBindings;
		public IntrinsicCatalog Catalog;
		public LesFlyweightCatalogServer CatalogServer;
		public LesNetworkIdentityMap ServerIdentities;
		public LesServerReplicationAdapter ServerReplication;
		public LesUniverseTickDriver ServerDriver;
		public uint ServerTick;
		public UniverseEntityRef AnchorCanonical;

		// Published records.
		public IntrinsicRef UnitRecord;
		public IntrinsicRef SecretRecord;

		public FlyweightClientState ClientA;
		public FlyweightClientState ClientB;

		/// <summary>One client side of the proof.</summary>
		public sealed class FlyweightClientState
		{
			public string Name;
			public LesClientSession Session;
			public EntityUniverse Universe;
			public ArchECSEntityManager ProjectionWorld;
			public IntrinsicRegistry Registry;
			public FlyweightEntityAccess Bindings;
			public LesFlyweightCatalogSync CatalogSync;
			public LesNetworkIdentityMap Identities;
			public uint Tick;

			/// <summary>Replicated replica LES key -> resolved projection.</summary>
			public readonly Dictionary<LesNetworkEntityKey, FlyweightProjection> Projected =
				new Dictionary<LesNetworkEntityKey, FlyweightProjection>();

			/// <summary>Anchor manifest verification failures observed by this client.</summary>
			public string AnchorVerificationFailure;

			/// <summary>Whether the anchor manifest verified.</summary>
			public bool AnchorVerified;
		}

		/// <summary>A projected flyweight replica: the canonical entity and the exact record it resolved to.</summary>
		public readonly struct FlyweightProjection
		{
			public readonly UniverseEntityRef Canonical;
			public readonly IntrinsicRef Record;
			public readonly int Alias;

			public FlyweightProjection(UniverseEntityRef canonical, IntrinsicRef record, int alias)
			{
				Canonical = canonical;
				Record = record;
				Alias = alias;
			}
		}

		public FlyweightNetworkFixture()
		{
			try
			{
				Construct();
			}
			catch
			{
				Dispose();
				throw;
			}
		}

		private void Construct()
		{
			typesMap = FlyweightTypes.Build();

			// The catalog manifest hash rides as an unmanaged synced struct.
			EntityManager.RegisterFieldType<CatalogManifestHash>();

			Server = new LesServerSession(typesMap, HeaderByte, TickRate, ServerSendRate.EqualToFPS);
			Require(Server.Start(0));

			ServerUniverse = new EntityUniverse(universeId: 1);
			SimulationWorld = new ArchECSEntityManager();
			Require(ServerUniverse.TryRegisterDomain(SimulationDomainId, SimulationWorld));
			SimulationWorld.Prototypes.TryAddPrototype(new PrototypeRef(UnitPrototype), Array.Empty<object>());

			ServerRegistry = new IntrinsicRegistry();
			ServerRegistry.RegisterComponent<FlyweightStatsComponent>(StatsComponentId, OwningDomain);
			ServerBindings = new FlyweightEntityAccess(ServerRegistry, SimulationWorld, OwningDomain);

			PublishRecords();
			Catalog = IntrinsicCatalogBuilder.Build(
				ServerRegistry, new[] { UnitDefinition }, CatalogVersion);
			CatalogServer = new LesFlyweightCatalogServer(Catalog);

			ServerIdentities = new LesNetworkIdentityMap(sessionEpoch: 1);
			ServerReplication = new LesServerReplicationAdapter(
				Server.EntityManager, ServerUniverse, SimulationDomainId, ServerIdentities);

			ServerDriver = new LesUniverseTickDriver(Server.EntityManager, ServerUniverse);

			ClientA = CreateClient("A", sessionEpoch: 2);
			ClientB = CreateClient("B", sessionEpoch: 3);

			ClientA.Session.Connect("127.0.0.1", Server.ListenPort);
			PumpConnection(() => ClientA.Session.IsConnected && Server.EntityManager.PlayersCount >= 1, 5.0);
			ClientB.Session.Connect("127.0.0.1", Server.ListenPort);
			PumpConnection(() => ClientB.Session.IsConnected && Server.EntityManager.PlayersCount >= 2, 5.0);

			Require(ClientA.Session.IsConnected);
			Require(ClientB.Session.IsConnected);

			WireClient(ClientA);
			WireClient(ClientB);
		}

		private FlyweightClientState CreateClient(string name, long sessionEpoch)
		{
			var state = new FlyweightClientState { Name = name };
			state.Session = new LesClientSession(typesMap, HeaderByte);

			state.Universe = new EntityUniverse(universeId: 2);
			state.ProjectionWorld = new ArchECSEntityManager();
			Require(state.Universe.TryRegisterDomain(ProjectionDomainId, state.ProjectionWorld));
			state.ProjectionWorld.Prototypes.TryAddPrototype(new PrototypeRef(UnitPrototype), Array.Empty<object>());

			// The client ships the same record content as the server.
			state.Registry = new IntrinsicRegistry();
			state.Registry.RegisterComponent<FlyweightStatsComponent>(StatsComponentId, OwningDomain);
			state.Bindings = new FlyweightEntityAccess(state.Registry, state.ProjectionWorld, OwningDomain);

			PublishRecordsTo(state.Registry);

			// The client's expected catalog is built from its shipped content;
			// identical content yields an identical manifest.
			var expected = IntrinsicCatalogBuilder.Build(
				state.Registry, new[] { UnitDefinition }, CatalogVersion);
			state.CatalogSync = new LesFlyweightCatalogSync(expected, state.Registry);

			state.Identities = new LesNetworkIdentityMap(sessionEpoch);
			return state;
		}

		private void PublishRecords()
		{
			UnitRecord = ServerRegistry.Publish(UnitDefinition, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(StatsComponentId, new FlyweightStatsComponent { Speed = 5.5f, Footwear = 1, Armor = 2 })
			});
			SecretRecord = ServerRegistry.Publish(SecretDefinition, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(StatsComponentId, new FlyweightStatsComponent { Speed = 99f, Footwear = 99, Armor = 99 })
			});
		}

		private static void PublishRecordsTo(IntrinsicRegistry registry)
		{
			registry.Publish(UnitDefinition, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(StatsComponentId, new FlyweightStatsComponent { Speed = 5.5f, Footwear = 1, Armor = 2 })
			});
			registry.Publish(SecretDefinition, new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(StatsComponentId, new FlyweightStatsComponent { Speed = 99f, Footwear = 99, Armor = 99 })
			});
		}

		private void WireClient(FlyweightClientState state)
		{
			Require(state.Session.EntityManager != null);

			// The catalog anchor: the server publishes the manifest; the client
			// verifies it against its expected catalog before any reference resolves.
			var anchorFilter = state.Session.EntityManager.GetEntities<FlyweightCatalogAnchorEntity>();
			anchorFilter.SubscribeToConstructed(anchor =>
			{
				if (!state.CatalogSync.TryReadAndVerifyAnchor(anchor, out var failure))
					state.AnchorVerificationFailure = failure;
				else
					state.AnchorVerified = true;
			}, false);

			// The flyweight replicas: resolve the catalog alias into the exact
			// local record, then project it.
			var replicaFilter = state.Session.EntityManager.GetEntities<FlyweightReplicaEntity>();
			replicaFilter.SubscribeToConstructed(replica => ProjectFlyweightReplica(state, replica), false);
			replicaFilter.OnDestroyed += replica => UnprojectFlyweightReplica(state, replica);
		}

		private void ProjectFlyweightReplica(FlyweightClientState state, FlyweightReplicaEntity replica)
		{
			var key = new LesNetworkEntityKey(replica.Id, replica.Version);
			if (state.Identities.TryResolve(key, out _))
				return;

			var alias = replica.CatalogAlias.Value;

			// Resolve the catalog alias into the client's exact local record; a
			// failure is honestly counted by the catalog sync and projects nothing.
			if (!state.CatalogSync.TryResolveBindingReference(alias, out var record, out _))
				return;

			var request = new SpawnRequest().WithPrototype(UnitPrototype);
			if (!state.Universe.TrySpawnCanonical(request, ProjectionDomainId, out var canonical, out _))
				return;

			if (!state.Universe.TryGetMembership(canonical, ProjectionDomainId, out var membership) ||
				!state.Identities.TryRegister(canonical, membership.DomainRef, key))
			{
				state.Universe.TryDespawnCanonical(canonical);
				return;
			}

			// Bind the projection to the exact resolved record — the exact
			// projection state.
			state.Bindings.TryBind(membership.DomainRef, record);

			state.Projected[key] = new FlyweightProjection(canonical, record, alias);
		}

		private void UnprojectFlyweightReplica(FlyweightClientState state, FlyweightReplicaEntity replica)
		{
			var key = new LesNetworkEntityKey(replica.Id, replica.Version);
			if (!state.Identities.TryResolve(key, out var identity))
				return;

			state.Identities.TryRemove(key);
			state.Projected.Remove(key);
			state.Universe.TryDespawnCanonical(identity.Canonical);
		}

		/// <summary>
		/// Spawns the catalog anchor on the server and publishes the catalog
		/// manifest into it.
		/// </summary>
		public void SpawnAnchor()
		{
			var anchor = Server.EntityManager.AddEntity<FlyweightCatalogAnchorEntity>(entity =>
			{
				CatalogServer.WriteCatalogManifest(entity);
			});
			Require(anchor != null);
		}

		/// <summary>
		/// Spawns a flyweight replica bound to a record: the server binds the
		/// canonical entity to the record, resolves the catalog alias of the
		/// binding, and replicates the alias + suppression mask + local state.
		/// </summary>
		/// <param name="record">The record the replica binds to.</param>
		/// <param name="suppressStats">Whether the binding suppresses the stats component at bind.</param>
		/// <param name="x">The initial local world X.</param>
		/// <param name="y">The initial local world Y.</param>
		/// <returns>The canonical reference of the replica.</returns>
		public UniverseEntityRef SpawnFlyweightReplica(
			IntrinsicRef record,
			bool suppressStats = false,
			float x = 0f,
			float y = 0f)
		{
			var request = new SpawnRequest().WithPrototype(UnitPrototype);
			Require(ServerUniverse.TrySpawnCanonical(request, SimulationDomainId, out var canonical, out var error));

			var domainRef = GetDomainRef(canonical);

			FlyweightSpawnRecipe? recipe = suppressStats
				? new FlyweightSpawnRecipe(record, null, new[] { typeof(FlyweightStatsComponent) })
				: (FlyweightSpawnRecipe?)null;

			Require(ServerBindings.TryBind(domainRef, record, recipe));

			// The recipe's initial suppression applies through the reset path,
			// which sets the binding's inline suppression mask.
			if (suppressStats)
				Require(ServerBindings.ResetToPrototype(domainRef));

			// Read the binding's pinned record and inline suppression mask, and
			// resolve the catalog alias the binding replicates as.
			Require(SimulationWorld.TryGetEntity(domainRef, out var descriptor));
			Require(descriptor.TryGetComponent<FlyweightBinding>(out var binding));

			int alias = 0;
			Require(CatalogServer.TryResolveAliasForRecord(ServerRegistry, binding.Record, out alias, out _));

			var replica = ServerReplication.AddNetworkEntity<FlyweightReplicaEntity>(canonical, entity =>
			{
				entity.CatalogAlias.Value = alias;
				entity.SuppressionMask.Value = binding.SuppressionMask;
				entity.WorldX.Value = x;
				entity.WorldY.Value = y;
				entity.GatedHealth.Value = 100f;
			});
			Require(replica != null);
			return canonical;
		}

		/// <summary>
		/// Writes the replica's local state and stamps it for publication.
		/// </summary>
		public void SetReplicaLocalState(UniverseEntityRef canonical, float x, float y)
		{
			var replica = GetServerEntity<FlyweightReplicaEntity>(canonical);
			Require(replica != null);
			replica.WorldX.Value = x;
			replica.WorldY.Value = y;
		}

		/// <summary>
		/// Writes the replica's sync-group-gated field for publication.
		/// </summary>
		public void SetReplicaGatedHealth(UniverseEntityRef canonical, float health)
		{
			var replica = GetServerEntity<FlyweightReplicaEntity>(canonical);
			Require(replica != null);
			replica.GatedHealth.Value = health;
		}

		/// <summary>Toggles a sync group for a connected player on a replicated entity.</summary>
		public void ToggleSyncGroup(FlyweightClientState client, UniverseEntityRef canonical, SyncGroup group, bool enabled)
		{
			var player = ReferenceEquals(client, ClientA)
				? Server.EntityManager.GetPlayer(1)
				: Server.EntityManager.GetPlayer(2);
			Require(player != null);
			ServerReplication.ToggleSyncGroup(player, canonical, group, enabled);
		}

		public EntityRef GetDomainRef(UniverseEntityRef canonical)
		{
			Require(ServerUniverse.TryGetMembership(canonical, SimulationDomainId, out var membership));
			return membership.DomainRef;
		}

		public T GetServerEntity<T>(UniverseEntityRef canonical) where T : EntityLogic
		{
			if (!ServerIdentities.TryGetKey(canonical, out var key))
				return null;

			return Server.EntityManager.TryGetEntityById<T>(
				new EntitySharedReference(key.EntityId, key.Version), out var entity)
				? entity
				: null;
		}

		public FlyweightReplicaEntity GetClientReplica(FlyweightClientState state)
		{
			foreach (var replica in state.Session.EntityManager.GetEntities<FlyweightReplicaEntity>())
				return replica;

			return null;
		}

		public void StepOnce()
		{
			ServerTick++;
			Server.PollTransport();
			ServerDriver.RunTick(ServerTick);
			StepClient(ClientA);
			StepClient(ClientB);
		}

		private void StepClient(FlyweightClientState state)
		{
			// Poll the transport and update the client replication manager so
			// received state is applied and constructed callbacks fire.
			state.Session.Update();
			state.Tick++;
		}

		public bool PumpUntil(Func<bool> condition, double timeoutSeconds = 5.0)
		{
			var stopwatch = Stopwatch.StartNew();
			while (stopwatch.Elapsed.TotalSeconds < timeoutSeconds)
			{
				StepOnce();
				if (condition())
					return true;
				Thread.Sleep(1);
			}

			return condition();
		}

		public void PumpSeconds(double seconds)
		{
			var stopwatch = Stopwatch.StartNew();
			while (stopwatch.Elapsed.TotalSeconds < seconds)
			{
				StepOnce();
				Thread.Sleep(1);
			}
		}

		private void PumpConnection(Func<bool> condition, double timeoutSeconds)
		{
			var stopwatch = Stopwatch.StartNew();
			while (stopwatch.Elapsed.TotalSeconds < timeoutSeconds)
			{
				Server.Update();
				ClientA.Session.Update();
				ClientB.Session.Update();
				if (condition())
					return;
				Thread.Sleep(1);
			}
		}

		private static void Require(bool condition)
		{
			if (!condition)
				throw new InvalidOperationException("Harness precondition failed.");
		}

		public void Dispose()
		{
			ClientA?.Session?.Dispose();
			ClientB?.Session?.Dispose();
			Server?.Dispose();
			ServerUniverse?.Dispose();
			ClientA?.Universe?.Dispose();
			ClientB?.Universe?.Dispose();
		}
	}
}