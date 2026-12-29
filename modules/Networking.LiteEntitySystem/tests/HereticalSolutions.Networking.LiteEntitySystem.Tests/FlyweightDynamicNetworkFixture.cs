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
	/// The dynamic-catalog and sparse-deviation proof harness: one LES server
	/// session and two real client sessions over loopback LiteNetLib transport,
	/// each side composed over its own entity universe. The server owns the
	/// intrinsic registry, the flyweight binding surface, the versioned public
	/// baseline catalog, the dynamic-catalog publisher, and the deviation
	/// publishers; each client owns its registry (shipped record content), its
	/// baseline catalog sync, its dynamic-catalog receiver and sync, and
	/// deviation appliers that project the replicated (or locally predicted)
	/// deviation state onto flyweight projections. The harness proves the
	/// runtime catalog updates, alias negotiation, sparse deviation replication,
	/// and the prediction-lifecycle rollback behaviour end to end over real
	/// transport.
	/// </summary>
	public sealed class FlyweightDynamicNetworkFixture : IDisposable
	{
		public const byte HeaderByte = 0x5D;
		public const int SimulationDomainId = 1;
		public const int ProjectionDomainId = 1;
		public const byte TickRate = 120;
		public const uint CatalogVersion = 7;
		public const string OwningDomain = "FlyweightDynamicProofDomain";
		public const string UnitPrototype = "unit";
		public const float MoveStep = 0.25f;

		public const uint StatsComponentId = 1;
		public const uint VitalityComponentId = 2;
		public const uint MovementComponentId = 3;
		public const uint AppearanceComponentId = 4;

		public static readonly IntrinsicDefinitionId UnitDefinition = new IntrinsicDefinitionId("Unit.Orc.Grunt");
		public static readonly IntrinsicDefinitionId VeteranDefinition = new IntrinsicDefinitionId("Unit.Orc.Veteran");
		public static readonly IntrinsicDefinitionId SecretDefinition = new IntrinsicDefinitionId("Unit.Secret.Hidden");

		private EntityTypesMap<FlyweightDynamicEntities> typesMap;

		// Server side.
		public LesServerSession Server;
		public EntityUniverse ServerUniverse;
		public ArchECSEntityManager SimulationWorld;
		public IntrinsicRegistry ServerRegistry;
		public FlyweightEntityAccess ServerBindings;
		public IntrinsicCatalog Catalog;
		public LesFlyweightCatalogServer CatalogServer;
		public IntrinsicDynamicCatalogPublisher DynamicPublisher;
		public LesFlyweightDynamicCatalogServer DynamicCatalogServer;
		public LesNetworkIdentityMap ServerIdentities;
		public LesServerReplicationAdapter ServerReplication;
		public LesUniverseTickDriver ServerDriver;
		public uint ServerTick;

		public LesFlyweightDeviationPublisher<DeviationReplicaEntity> ReplicaDeviations;
		public LesFlyweightDeviationPublisher<DeviationPawnEntity> PawnDeviations;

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
			public IntrinsicDynamicCatalogReceiver DynamicReceiver;
			public LesFlyweightDynamicCatalogSync DynamicSync;
			public LesNetworkIdentityMap Identities;
			public uint Tick;

			public LesFlyweightDeviationApplier<DeviationReplicaEntity> ReplicaDeviations;
			public LesFlyweightDeviationApplier<DeviationPawnEntity> PawnDeviations;

			/// <summary>The dynamic catalog anchor once constructed on this client.</summary>
			public DynamicCatalogAnchorEntity DynamicAnchor;

			/// <summary>Replicated replica LES key -> projection.</summary>
			public readonly Dictionary<LesNetworkEntityKey, DeviationProjection> ProjectedReplicas =
				new Dictionary<LesNetworkEntityKey, DeviationProjection>();

			/// <summary>Predicted pawn LES key -> projection.</summary>
			public readonly Dictionary<LesNetworkEntityKey, PawnProjection> ProjectedPawns =
				new Dictionary<LesNetworkEntityKey, PawnProjection>();

			/// <summary>Full-record baseline pawn LES key -> projection.</summary>
			public readonly Dictionary<LesNetworkEntityKey, PawnProjection> ProjectedFullRecordPawns =
				new Dictionary<LesNetworkEntityKey, PawnProjection>();

			/// <summary>Anchor manifest verification failures observed by this client.</summary>
			public string AnchorVerificationFailure;

			/// <summary>Whether the baseline anchor manifest verified.</summary>
			public bool AnchorVerified;

			/// <summary>The last dynamic-update application failure observed.</summary>
			public string DynamicApplyFailure;

			/// <summary>The last replica projection resolution failure observed.</summary>
			public string ReplicaResolutionFailure;
		}

		/// <summary>A projected deviation replica: the canonical entity, its domain ref, the resolved record, and the wire entity.</summary>
		public readonly struct DeviationProjection
		{
			public readonly UniverseEntityRef Canonical;
			public readonly EntityRef DomainRef;
			public readonly IntrinsicRef Record;
			public readonly int Alias;
			public readonly DeviationReplicaEntity Replica;

			public DeviationProjection(
				UniverseEntityRef canonical,
				EntityRef domainRef,
				IntrinsicRef record,
				int alias,
				DeviationReplicaEntity replica)
			{
				Canonical = canonical;
				DomainRef = domainRef;
				Record = record;
				Alias = alias;
				Replica = replica;
			}
		}

		/// <summary>A projected predicted pawn: the canonical entity, its domain ref, the resolved record, and the wire entity.</summary>
		public readonly struct PawnProjection
		{
			public readonly UniverseEntityRef Canonical;
			public readonly EntityRef DomainRef;
			public readonly IntrinsicRef Record;
			public readonly int Alias;
			public readonly DeviationPawnEntity Pawn;

			public PawnProjection(
				UniverseEntityRef canonical,
				EntityRef domainRef,
				IntrinsicRef record,
				int alias,
				DeviationPawnEntity pawn)
			{
				Canonical = canonical;
				DomainRef = domainRef;
				Record = record;
				Alias = alias;
				Pawn = pawn;
			}
		}

		/// <summary>The published baseline record.</summary>
		public IntrinsicRef UnitRecord;

		public FlyweightDynamicNetworkFixture()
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
			typesMap = FlyweightDynamicTypes.Build();

			// The unmanaged synced structs ride the replication stream's raw-byte
			// field synchronization.
			EntityManager.RegisterFieldType<CatalogManifestHash>();
			EntityManager.RegisterFieldType<FlyweightCatalogUpdateWire>();
			EntityManager.RegisterFieldType<FlyweightStatsComponent>();
			EntityManager.RegisterFieldType<FlyweightVitalityComponent>();
			EntityManager.RegisterFieldType<FlyweightMovementComponent>();
			EntityManager.RegisterFieldType<FlyweightAppearanceComponent>();
			EntityManager.RegisterFieldType<FlyweightFullRecordWire>();

			Server = new LesServerSession(typesMap, HeaderByte, TickRate, ServerSendRate.EqualToFPS);
			Require(Server.Start(0));

			ServerUniverse = new EntityUniverse(universeId: 1);
			SimulationWorld = new ArchECSEntityManager();
			Require(ServerUniverse.TryRegisterDomain(SimulationDomainId, SimulationWorld));
			SimulationWorld.Prototypes.TryAddPrototype(new PrototypeRef(UnitPrototype), Array.Empty<object>());

			ServerRegistry = new IntrinsicRegistry();
			RegisterComponents(ServerRegistry);
			ServerBindings = new FlyweightEntityAccess(ServerRegistry, SimulationWorld, OwningDomain);

			PublishBaselineRecord();

			Catalog = IntrinsicCatalogBuilder.Build(ServerRegistry, new[] { UnitDefinition }, CatalogVersion);
			CatalogServer = new LesFlyweightCatalogServer(Catalog);

			DynamicPublisher = new IntrinsicDynamicCatalogPublisher(
				ServerRegistry,
				Catalog,
				new[] { UnitDefinition, VeteranDefinition });
			DynamicCatalogServer = new LesFlyweightDynamicCatalogServer();

			ReplicaDeviations = new LesFlyweightDeviationPublisher<DeviationReplicaEntity>();
			RegisterReplicaDeviationFields(ReplicaDeviations);

			PawnDeviations = new LesFlyweightDeviationPublisher<DeviationPawnEntity>();
			RegisterPawnDeviationFields(PawnDeviations);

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

		private static void RegisterComponents(IntrinsicRegistry registry)
		{
			registry.RegisterComponent<FlyweightStatsComponent>(StatsComponentId, OwningDomain);
			registry.RegisterComponent<FlyweightVitalityComponent>(VitalityComponentId, OwningDomain);
			registry.RegisterComponent<FlyweightMovementComponent>(MovementComponentId, OwningDomain);
			registry.RegisterComponent<FlyweightAppearanceComponent>(AppearanceComponentId, OwningDomain);
		}

		private void PublishBaselineRecord()
		{
			UnitRecord = ServerRegistry.Publish(UnitDefinition, BaselineComponents(5.5f));
		}

		public static List<IntrinsicComponentEntry> BaselineComponents(float speed) =>
			new List<IntrinsicComponentEntry>
			{
				new IntrinsicComponentEntry(StatsComponentId, new FlyweightStatsComponent { Speed = speed, Footwear = 1, Armor = 2 }),
				new IntrinsicComponentEntry(VitalityComponentId, new FlyweightVitalityComponent { Health = 100, MaxHealth = 100, Shield = 10 }),
				new IntrinsicComponentEntry(MovementComponentId, new FlyweightMovementComponent { MoveSpeed = 3.5f, RotationSpeed = 90f }),
				new IntrinsicComponentEntry(AppearanceComponentId, new FlyweightAppearanceComponent { ColorR = 200, ColorG = 100, ColorB = 50, Style = 3 }),
			};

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
			RegisterComponents(state.Registry);
			state.Registry.Publish(UnitDefinition, BaselineComponents(5.5f));
			state.Bindings = new FlyweightEntityAccess(state.Registry, state.ProjectionWorld, OwningDomain);

			var expected = IntrinsicCatalogBuilder.Build(state.Registry, new[] { UnitDefinition }, CatalogVersion);
			state.CatalogSync = new LesFlyweightCatalogSync(expected, state.Registry);

			state.DynamicReceiver = new IntrinsicDynamicCatalogReceiver(expected, state.Registry);
			state.DynamicSync = new LesFlyweightDynamicCatalogSync(state.DynamicReceiver);

			state.ReplicaDeviations = new LesFlyweightDeviationApplier<DeviationReplicaEntity>();
			RegisterReplicaApplyFields(state);

			state.PawnDeviations = new LesFlyweightDeviationApplier<DeviationPawnEntity>();
			RegisterPawnApplyFields(state);

			state.Identities = new LesNetworkIdentityMap(sessionEpoch);
			return state;
		}

		private void RegisterReplicaDeviationFields(LesFlyweightDeviationPublisher<DeviationReplicaEntity> publisher)
		{
			publisher.RegisterDeviationField<FlyweightStatsComponent>(
				reference => ServerBindings.TryResolveEffective(reference, out FlyweightEffectiveResult<FlyweightStatsComponent> result) &&
					result.Source == EFlyweightEffectiveSource.Deviation,
				reference =>
				{
					ServerBindings.TryResolveEffective(reference, out FlyweightEffectiveResult<FlyweightStatsComponent> result);
					return result.Value;
				},
				(entity, value) => entity.StatsOverridden.Value = value,
				(entity, value) => entity.StatsValue.Value = value);

			publisher.RegisterDeviationField<FlyweightVitalityComponent>(
				reference => ServerBindings.TryResolveEffective(reference, out FlyweightEffectiveResult<FlyweightVitalityComponent> result) &&
					result.Source == EFlyweightEffectiveSource.Deviation,
				reference =>
				{
					ServerBindings.TryResolveEffective(reference, out FlyweightEffectiveResult<FlyweightVitalityComponent> result);
					return result.Value;
				},
				(entity, value) => entity.VitalityOverridden.Value = value,
				(entity, value) => entity.VitalityValue.Value = value);

			publisher.RegisterDeviationField<FlyweightMovementComponent>(
				reference => ServerBindings.TryResolveEffective(reference, out FlyweightEffectiveResult<FlyweightMovementComponent> result) &&
					result.Source == EFlyweightEffectiveSource.Deviation,
				reference =>
				{
					ServerBindings.TryResolveEffective(reference, out FlyweightEffectiveResult<FlyweightMovementComponent> result);
					return result.Value;
				},
				(entity, value) => entity.MovementOverridden.Value = value,
				(entity, value) => entity.MovementValue.Value = value);

			publisher.RegisterDeviationField<FlyweightAppearanceComponent>(
				reference => ServerBindings.TryResolveEffective(reference, out FlyweightEffectiveResult<FlyweightAppearanceComponent> result) &&
					result.Source == EFlyweightEffectiveSource.Deviation,
				reference =>
				{
					ServerBindings.TryResolveEffective(reference, out FlyweightEffectiveResult<FlyweightAppearanceComponent> result);
					return result.Value;
				},
				(entity, value) => entity.AppearanceOverridden.Value = value,
				(entity, value) => entity.AppearanceValue.Value = value);
		}

		private void RegisterPawnDeviationFields(LesFlyweightDeviationPublisher<DeviationPawnEntity> publisher)
		{
			publisher.RegisterDeviationField<FlyweightStatsComponent>(
				reference => ServerBindings.TryResolveEffective(reference, out FlyweightEffectiveResult<FlyweightStatsComponent> result) &&
					result.Source == EFlyweightEffectiveSource.Deviation,
				reference =>
				{
					ServerBindings.TryResolveEffective(reference, out FlyweightEffectiveResult<FlyweightStatsComponent> result);
					return result.Value;
				},
				(entity, value) => entity.StatsOverridden.Value = value,
				(entity, value) => entity.StatsValue.Value = value);

			publisher.RegisterDeviationField<FlyweightVitalityComponent>(
				reference => ServerBindings.TryResolveEffective(reference, out FlyweightEffectiveResult<FlyweightVitalityComponent> result) &&
					result.Source == EFlyweightEffectiveSource.Deviation,
				reference =>
				{
					ServerBindings.TryResolveEffective(reference, out FlyweightEffectiveResult<FlyweightVitalityComponent> result);
					return result.Value;
				},
				(entity, value) => entity.VitalityOverridden.Value = value,
				(entity, value) => entity.VitalityValue.Value = value);
		}

		private void RegisterReplicaApplyFields(FlyweightClientState state)
		{
			state.ReplicaDeviations.RegisterDeviationField<FlyweightStatsComponent>(
				replica => replica.StatsOverridden.Value,
				replica => replica.StatsValue.Value,
				(reference, value) => state.Bindings.SetEffective(reference, value),
				reference => { state.Bindings.Revert<FlyweightStatsComponent>(reference); });

			state.ReplicaDeviations.RegisterDeviationField<FlyweightVitalityComponent>(
				replica => replica.VitalityOverridden.Value,
				replica => replica.VitalityValue.Value,
				(reference, value) => state.Bindings.SetEffective(reference, value),
				reference => { state.Bindings.Revert<FlyweightVitalityComponent>(reference); });

			state.ReplicaDeviations.RegisterDeviationField<FlyweightMovementComponent>(
				replica => replica.MovementOverridden.Value,
				replica => replica.MovementValue.Value,
				(reference, value) => state.Bindings.SetEffective(reference, value),
				reference => { state.Bindings.Revert<FlyweightMovementComponent>(reference); });

			state.ReplicaDeviations.RegisterDeviationField<FlyweightAppearanceComponent>(
				replica => replica.AppearanceOverridden.Value,
				replica => replica.AppearanceValue.Value,
				(reference, value) => state.Bindings.SetEffective(reference, value),
				reference => { state.Bindings.Revert<FlyweightAppearanceComponent>(reference); });
		}

		private void RegisterPawnApplyFields(FlyweightClientState state)
		{
			state.PawnDeviations.RegisterDeviationField<FlyweightStatsComponent>(
				pawn => pawn.StatsOverridden.Value,
				pawn => pawn.StatsValue.Value,
				(reference, value) => state.Bindings.SetEffective(reference, value),
				reference => { state.Bindings.Revert<FlyweightStatsComponent>(reference); });

			state.PawnDeviations.RegisterDeviationField<FlyweightVitalityComponent>(
				pawn => pawn.VitalityOverridden.Value,
				pawn => pawn.VitalityValue.Value,
				(reference, value) => state.Bindings.SetEffective(reference, value),
				reference => { state.Bindings.Revert<FlyweightVitalityComponent>(reference); });
		}

		private void WireClient(FlyweightClientState state)
		{
			Require(state.Session.EntityManager != null);

			var staticAnchorFilter = state.Session.EntityManager.GetEntities<FlyweightCatalogAnchorEntity>();
			staticAnchorFilter.SubscribeToConstructed(anchor =>
			{
				if (!state.CatalogSync.TryReadAndVerifyAnchor(anchor, out var failure))
					state.AnchorVerificationFailure = failure;
				else
					state.AnchorVerified = true;
			}, false);

			var dynamicAnchorFilter = state.Session.EntityManager.GetEntities<DynamicCatalogAnchorEntity>();
			dynamicAnchorFilter.SubscribeToConstructed(anchor =>
			{
				state.DynamicAnchor = anchor;

				// An update delivered with the construction applies immediately.
				if (!state.DynamicSync.TryReadAndApplyAnchor(anchor, out var failure))
					state.DynamicApplyFailure = failure ?? "unknown";
			}, false);

			var replicaFilter = state.Session.EntityManager.GetEntities<DeviationReplicaEntity>();
			replicaFilter.SubscribeToConstructed(replica => ProjectDeviationReplica(state, replica), false);
			replicaFilter.OnDestroyed += replica =>
			{
				var key = new LesNetworkEntityKey(replica.Id, replica.Version);
				if (state.ProjectedReplicas.Remove(key) &&
					state.Identities.TryResolve(key, out var identity))
				{
					state.Identities.TryRemove(key);
					state.Universe.TryDespawnCanonical(identity.Canonical);
				}
			};

			var pawnFilter = state.Session.EntityManager.GetEntities<DeviationPawnEntity>();
			pawnFilter.SubscribeToConstructed(pawn => ProjectPawn(state, pawn), false);
			pawnFilter.OnDestroyed += pawn =>
			{
				var key = new LesNetworkEntityKey(pawn.Id, pawn.Version);
				if (state.ProjectedPawns.Remove(key) &&
					state.Identities.TryResolve(key, out var identity))
				{
					state.Identities.TryRemove(key);
					state.Universe.TryDespawnCanonical(identity.Canonical);
				}
			};

			var fullPawnFilter = state.Session.EntityManager.GetEntities<FullRecordPawnEntity>();
			fullPawnFilter.SubscribeToConstructed(pawn => ProjectFullRecordPawn(state, pawn), false);
			fullPawnFilter.OnDestroyed += pawn =>
			{
				var key = new LesNetworkEntityKey(pawn.Id, pawn.Version);
				if (state.ProjectedFullRecordPawns.Remove(key) &&
					state.Identities.TryResolve(key, out var identity))
				{
					state.Identities.TryRemove(key);
					state.Universe.TryDespawnCanonical(identity.Canonical);
				}
			};
		}

		private void ProjectFullRecordPawn(FlyweightClientState state, FullRecordPawnEntity pawn)
		{
			var key = new LesNetworkEntityKey(pawn.Id, pawn.Version);
			if (state.ProjectedFullRecordPawns.ContainsKey(key))
				return;

			var alias = pawn.CatalogAlias.Value;

			if (!state.DynamicReceiver.TryResolveBindingReference(alias, out var record, out var failure))
			{
				state.ReplicaResolutionFailure = failure;
				return;
			}

			var request = new SpawnRequest().WithPrototype(UnitPrototype);
			if (!state.Universe.TrySpawnCanonical(request, ProjectionDomainId, out var canonical, out _))
				return;

			if (!state.Universe.TryGetMembership(canonical, ProjectionDomainId, out var membership) ||
				!state.Identities.TryRegister(canonical, membership.DomainRef, key))
			{
				state.Universe.TryDespawnCanonical(canonical);
				return;
			}

			state.Bindings.TryBind(membership.DomainRef, record);
			ApplyFullRecord(state, membership.DomainRef, pawn);

			state.ProjectedFullRecordPawns[key] = new PawnProjection(canonical, membership.DomainRef, record, alias, null);
		}

		private static void ApplyFullRecord(FlyweightClientState state, EntityRef domainRef, FullRecordPawnEntity pawn)
		{
			// The full-replication baseline applies the entire replicated
			// record payload on every delivery.
			var wire = pawn.FullRecord.Value;
			state.Bindings.SetEffective(domainRef, new FlyweightStatsComponent
			{
				Speed = wire.StatsSpeed,
				Footwear = wire.StatsFootwear,
				Armor = wire.StatsArmor,
			});
			state.Bindings.SetEffective(domainRef, new FlyweightVitalityComponent
			{
				Health = wire.VitalityHealth,
				MaxHealth = wire.VitalityMaxHealth,
				Shield = wire.VitalityShield,
			});
			state.Bindings.SetEffective(domainRef, new FlyweightMovementComponent
			{
				MoveSpeed = wire.MovementMoveSpeed,
				RotationSpeed = wire.MovementRotationSpeed,
			});
			state.Bindings.SetEffective(domainRef, new FlyweightAppearanceComponent
			{
				ColorR = wire.AppearanceColorR,
				ColorG = wire.AppearanceColorG,
				ColorB = wire.AppearanceColorB,
				Style = wire.AppearanceStyle,
			});
		}

		private void ProjectDeviationReplica(FlyweightClientState state, DeviationReplicaEntity replica)
		{
			var key = new LesNetworkEntityKey(replica.Id, replica.Version);
			if (state.ProjectedReplicas.ContainsKey(key))
				return;

			var alias = replica.CatalogAlias.Value;

			// Resolve the catalog alias through the dynamic receiver: the exact
			// record with the pinned content hash verified. A stale or unknown
			// alias fails honestly and projects nothing — no substitution.
			if (!state.DynamicReceiver.TryResolveBindingReference(alias, out var record, out var failure))
			{
				state.ReplicaResolutionFailure = failure;
				return;
			}

			var request = new SpawnRequest().WithPrototype(UnitPrototype);
			if (!state.Universe.TrySpawnCanonical(request, ProjectionDomainId, out var canonical, out _))
				return;

			if (!state.Universe.TryGetMembership(canonical, ProjectionDomainId, out var membership) ||
				!state.Identities.TryRegister(canonical, membership.DomainRef, key))
			{
				state.Universe.TryDespawnCanonical(canonical);
				return;
			}

			state.Bindings.TryBind(membership.DomainRef, record);

			// Apply the replicated deviation state (idempotent; the tick loop
			// re-applies after any field change or rollback).
			state.ReplicaDeviations.TryApply(membership.DomainRef, replica, out _, out _);

			state.ProjectedReplicas[key] = new DeviationProjection(canonical, membership.DomainRef, record, alias, replica);
		}

		private void ProjectPawn(FlyweightClientState state, DeviationPawnEntity pawn)
		{
			var key = new LesNetworkEntityKey(pawn.Id, pawn.Version);
			if (state.ProjectedPawns.ContainsKey(key))
				return;

			var alias = pawn.CatalogAlias.Value;

			if (!state.DynamicReceiver.TryResolveBindingReference(alias, out var record, out var failure))
			{
				state.ReplicaResolutionFailure = failure;
				return;
			}

			var request = new SpawnRequest().WithPrototype(UnitPrototype);
			if (!state.Universe.TrySpawnCanonical(request, ProjectionDomainId, out var canonical, out _))
				return;

			if (!state.Universe.TryGetMembership(canonical, ProjectionDomainId, out var membership) ||
				!state.Identities.TryRegister(canonical, membership.DomainRef, key))
			{
				state.Universe.TryDespawnCanonical(canonical);
				return;
			}

			state.Bindings.TryBind(membership.DomainRef, record);
			state.PawnDeviations.TryApply(membership.DomainRef, pawn, out _, out _);

			state.ProjectedPawns[key] = new PawnProjection(canonical, membership.DomainRef, record, alias, pawn);
		}

		/// <summary>
		/// Spawns the baseline catalog anchor on the server and publishes the
		/// catalog manifest into it.
		/// </summary>
		public void SpawnStaticAnchor()
		{
			var anchor = Server.EntityManager.AddEntity<FlyweightCatalogAnchorEntity>(entity =>
			{
				CatalogServer.WriteCatalogManifest(entity);
			});
			Require(anchor != null);
		}

		/// <summary>
		/// Spawns the dynamic catalog anchor on the server. The anchor starts
		/// empty (sequence zero); runtime updates are delivered through it.
		/// </summary>
		public void SpawnDynamicAnchor()
		{
			var anchor = Server.EntityManager.AddEntity<DynamicCatalogAnchorEntity>(entity => { });
			Require(anchor != null);
		}

		/// <summary>
		/// Catalogs a dynamically published record and delivers the update
		/// through the dynamic anchor.
		/// </summary>
		public bool PublishDynamicRecord(
			IntrinsicDefinitionId definitionId,
			IReadOnlyList<IntrinsicComponentEntry> components,
			out string failure)
		{
			failure = null;

			var anchor = GetServerDynamicAnchor();
			Require(anchor != null);

			if (!DynamicPublisher.TryPublishRecord(definitionId, components, out var update, out failure))
				return false;

			return DynamicCatalogServer.TryWriteUpdate(update, anchor, out failure);
		}

		/// <summary>
		/// Delivers the full-catalog resync through the dynamic anchor.
		/// </summary>
		public bool WriteDynamicResync(out string failure)
		{
			var anchor = GetServerDynamicAnchor();
			Require(anchor != null);

			if (!DynamicPublisher.TryCreateFullResync(out var resync, out failure))
				return false;

			return DynamicCatalogServer.TryWriteUpdate(resync, anchor, out failure);
		}

		private DynamicCatalogAnchorEntity GetServerDynamicAnchor()
		{
			foreach (var anchor in Server.EntityManager.GetEntities<DynamicCatalogAnchorEntity>())
				return anchor;

			return null;
		}

		/// <summary>
		/// Spawns a flyweight replica bound to a record: the server binds the
		/// canonical entity, replicates the catalog alias + suppression mask, and
		/// publishes the entity's current deviation state through the sparse
		/// deviation wire fields.
		/// </summary>
		public UniverseEntityRef SpawnDeviationReplica(
			IntrinsicRef record,
			bool suppressStats = false,
			float x = 0f,
			float y = 0f)
		{
			var request = new SpawnRequest().WithPrototype(UnitPrototype);
			Require(ServerUniverse.TrySpawnCanonical(request, SimulationDomainId, out var canonical, out _));

			var domainRef = GetDomainRef(canonical);

			FlyweightSpawnRecipe? recipe = suppressStats
				? new FlyweightSpawnRecipe(record, null, new[] { typeof(FlyweightStatsComponent) })
				: (FlyweightSpawnRecipe?)null;

			Require(ServerBindings.TryBind(domainRef, record, recipe));

			if (suppressStats)
				Require(ServerBindings.ResetToPrototype(domainRef));

			Require(SimulationWorld.TryGetEntity(domainRef, out var descriptor));
			Require(descriptor.TryGetComponent<FlyweightBinding>(out var binding));

			int alias = 0;
			Require(DynamicPublisher.TryResolveAliasForRecord(binding.Record, out alias, out var aliasFailure));

			var replica = ServerReplication.AddNetworkEntity<DeviationReplicaEntity>(canonical, entity =>
			{
				entity.CatalogAlias.Value = alias;
				entity.SuppressionMask.Value = binding.SuppressionMask;
				entity.WorldX.Value = x;
				entity.WorldY.Value = y;
			});
			Require(replica != null);

			// Publish the entity's current deviation state through the sparse
			// wire shape.
			PublishReplicaDeviations(canonical);

			return canonical;
		}

		/// <summary>
		/// Spawns an owned pawn for a client: the server binds the canonical
		/// entity, replicates the pawn with its catalog alias and deviation wire
		/// fields, and attaches the controller. When
		/// <paramref name="predictsLocally"/> is set, the pawn applies its
		/// controller's input to its position locally (prediction) on the owner
		/// client.
		/// </summary>
		public UniverseEntityRef SpawnPawn(FlyweightClientState client, byte playerId, bool predictsLocally = false)
		{
			var player = Server.EntityManager.GetPlayer(playerId);
			Require(player != null);

			var request = new SpawnRequest().WithPrototype(UnitPrototype);
			Require(ServerUniverse.TrySpawnCanonical(request, SimulationDomainId, out var canonical, out _));

			var domainRef = GetDomainRef(canonical);
			Require(ServerBindings.TryBind(domainRef, UnitRecord));

			Require(SimulationWorld.TryGetEntity(domainRef, out var descriptor));
			Require(descriptor.TryGetComponent<FlyweightBinding>(out var binding));

			int alias = 0;
			Require(DynamicPublisher.TryResolveAliasForRecord(binding.Record, out alias, out var aliasFailure));

			var pawn = ServerReplication.AddNetworkEntity<DeviationPawnEntity>(canonical, entity =>
			{
				entity.CatalogAlias.Value = alias;
				entity.WorldX.Value = 0f;
				entity.WorldY.Value = 0f;
				entity.PredictsLocally.Value = predictsLocally;
			});
			Require(pawn != null);

			Server.EntityManager.AddController<DeviationControllerEntity>(player, pawn, controller => { });

			PublishPawnDeviations(canonical);

			return canonical;
		}

		/// <summary>Sets a stats deviation on the server-side bound entity.</summary>
		public void SetStatsDeviation(UniverseEntityRef canonical, FlyweightStatsComponent value)
		{
			Require(ServerBindings.SetEffective(GetDomainRef(canonical), value));
		}

		/// <summary>Sets a vitality deviation on the server-side bound entity.</summary>
		public void SetVitalityDeviation(UniverseEntityRef canonical, FlyweightVitalityComponent value)
		{
			Require(ServerBindings.SetEffective(GetDomainRef(canonical), value));
		}

		/// <summary>Reverts the server-side stats deviation.</summary>
		public void RevertStatsDeviation(UniverseEntityRef canonical)
		{
			Require(ServerBindings.Revert<FlyweightStatsComponent>(GetDomainRef(canonical)));
		}

		/// <summary>Publishes the bound entity's current deviation state through the replica wire fields.</summary>
		public bool PublishReplicaDeviations(UniverseEntityRef canonical)
		{
			var replica = GetServerEntity<DeviationReplicaEntity>(canonical);
			Require(replica != null);
			return ReplicaDeviations.TryPublish(GetDomainRef(canonical), replica, out _, out _);
		}

		/// <summary>Publishes the bound entity's current deviation state through the pawn wire fields.</summary>
		public bool PublishPawnDeviations(UniverseEntityRef canonical)
		{
			var pawn = GetServerEntity<DeviationPawnEntity>(canonical);
			Require(pawn != null);
			return PawnDeviations.TryPublish(GetDomainRef(canonical), pawn, out _, out _);
		}

		/// <summary>
		/// Spawns a deviation replica whose construction already carries the
		/// server's deviation state — the full-state-at-construction path.
		/// </summary>
		public UniverseEntityRef SpawnDeviationReplicaWithStatsDeviation(
			IntrinsicRef record,
			FlyweightStatsComponent stats)
		{
			var request = new SpawnRequest().WithPrototype(UnitPrototype);
			Require(ServerUniverse.TrySpawnCanonical(request, SimulationDomainId, out var canonical, out _));

			var domainRef = GetDomainRef(canonical);
			Require(ServerBindings.TryBind(domainRef, record));
			Require(ServerBindings.SetEffective(domainRef, stats));

			Require(SimulationWorld.TryGetEntity(domainRef, out var descriptor));
			Require(descriptor.TryGetComponent<FlyweightBinding>(out var binding));

			int alias = 0;
			Require(DynamicPublisher.TryResolveAliasForRecord(binding.Record, out alias, out var aliasFailure));

			var replica = ServerReplication.AddNetworkEntity<DeviationReplicaEntity>(canonical, entity =>
			{
				entity.CatalogAlias.Value = alias;
				entity.SuppressionMask.Value = binding.SuppressionMask;
				entity.WorldX.Value = 0f;
				entity.WorldY.Value = 0f;
			});
			Require(replica != null);

			PublishReplicaDeviations(canonical);
			return canonical;
		}

		/// <summary>
		/// Spawns a full-record baseline pawn for a client: the server binds the
		/// canonical entity and replicates the entire record payload per change.
		/// </summary>
		public UniverseEntityRef SpawnFullRecordPawn(FlyweightClientState client, byte playerId, bool predictsLocally = false)
		{
			var player = Server.EntityManager.GetPlayer(playerId);
			Require(player != null);

			var request = new SpawnRequest().WithPrototype(UnitPrototype);
			Require(ServerUniverse.TrySpawnCanonical(request, SimulationDomainId, out var canonical, out _));

			var domainRef = GetDomainRef(canonical);
			Require(ServerBindings.TryBind(domainRef, UnitRecord));

			Require(SimulationWorld.TryGetEntity(domainRef, out var descriptor));
			Require(descriptor.TryGetComponent<FlyweightBinding>(out var binding));

			int alias = 0;
			Require(DynamicPublisher.TryResolveAliasForRecord(binding.Record, out alias, out var aliasFailure));

			var pawn = ServerReplication.AddNetworkEntity<FullRecordPawnEntity>(canonical, entity =>
			{
				entity.CatalogAlias.Value = alias;
				entity.WorldX.Value = 0f;
				entity.WorldY.Value = 0f;
				entity.PredictsLocally.Value = predictsLocally;
			});
			Require(pawn != null);

			Server.EntityManager.AddController<DeviationControllerEntity>(player, pawn, controller => { });

			PublishFullRecordPawnState(canonical);
			return canonical;
		}

		/// <summary>
		/// Replicates the bound entity's entire current record payload through
		/// the full-record wire packing — the full-replication baseline shape.
		/// </summary>
		public bool PublishFullRecordPawnState(UniverseEntityRef canonical)
		{
			var pawn = GetServerEntity<FullRecordPawnEntity>(canonical);
			Require(pawn != null);

			var domainRef = GetDomainRef(canonical);

			Require(ServerBindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightStatsComponent> stats));
			Require(ServerBindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightVitalityComponent> vitality));
			Require(ServerBindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightMovementComponent> movement));
			Require(ServerBindings.TryResolveEffective(domainRef, out FlyweightEffectiveResult<FlyweightAppearanceComponent> appearance));

			var wire = new FlyweightFullRecordWire
			{
				StatsSpeed = stats.Value.Speed,
				StatsFootwear = stats.Value.Footwear,
				StatsArmor = stats.Value.Armor,
				VitalityHealth = vitality.Value.Health,
				VitalityMaxHealth = vitality.Value.MaxHealth,
				VitalityShield = vitality.Value.Shield,
				MovementMoveSpeed = movement.Value.MoveSpeed,
				MovementRotationSpeed = movement.Value.RotationSpeed,
				AppearanceColorR = appearance.Value.ColorR,
				AppearanceColorG = appearance.Value.ColorG,
				AppearanceColorB = appearance.Value.ColorB,
				AppearanceStyle = appearance.Value.Style,
			};

			pawn.FullRecord.Value = wire;
			return true;
		}

		public FullRecordPawnEntity GetClientFullRecordPawn(FlyweightClientState state)
		{
			foreach (var pawn in state.Session.EntityManager.GetEntities<FullRecordPawnEntity>())
				return pawn;

			return null;
		}

		/// <summary>Queues the pawn's move input for the next send and steps for the given duration.</summary>
		public void SendPawnInput(FlyweightClientState client, float moveX, float moveY, double seconds)
		{
			var stopwatch = Stopwatch.StartNew();
			while (stopwatch.Elapsed.TotalSeconds < seconds)
			{
				var controller = GetClientController(client);
				controller?.SetInput(moveX, moveY);
				StepOnce();
				Thread.Sleep(1);
			}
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

		public DeviationReplicaEntity GetClientReplica(FlyweightClientState state)
		{
			foreach (var replica in state.Session.EntityManager.GetEntities<DeviationReplicaEntity>())
				return replica;

			return null;
		}

		public DeviationPawnEntity GetClientPawn(FlyweightClientState state)
		{
			foreach (var pawn in state.Session.EntityManager.GetEntities<DeviationPawnEntity>())
				return pawn;

			return null;
		}

		public DeviationControllerEntity GetClientController(FlyweightClientState state)
		{
			var pawn = GetClientPawn(state);
			return pawn?.Controller as DeviationControllerEntity;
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
			state.Session.Update();
			state.Tick++;

			// The dynamic catalog anchor: apply any newly delivered update.
			if (state.DynamicAnchor != null &&
				!state.DynamicSync.TryReadAndApplyAnchor(state.DynamicAnchor, out var failure))
			{
				state.DynamicApplyFailure = failure ?? "unknown";
			}

			// The deviation projections: apply the replicated (or locally
			// predicted) deviation state idempotently every tick, so a rollback
			// that restores the wire fields converges the projection through the
			// same surface.
			foreach (var projection in state.ProjectedReplicas.Values)
			{
				state.ReplicaDeviations.TryApply(projection.DomainRef, projection.Replica, out _, out _);
			}

			foreach (var projection in state.ProjectedPawns.Values)
			{
				state.PawnDeviations.TryApply(projection.DomainRef, projection.Pawn, out _, out _);
			}

			foreach (var kvp in state.ProjectedFullRecordPawns)
			{
				var pawn = state.Session.EntityManager.TryGetEntityById<FullRecordPawnEntity>(
					new EntitySharedReference(kvp.Key.EntityId, kvp.Key.Version), out var wirePawn)
					? wirePawn
					: null;
				if (pawn != null)
					ApplyFullRecord(state, kvp.Value.DomainRef, pawn);
			}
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