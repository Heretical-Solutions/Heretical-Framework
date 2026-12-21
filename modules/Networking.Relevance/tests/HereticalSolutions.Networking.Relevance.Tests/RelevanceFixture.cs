using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;
using HereticalSolutions.Networking.LiteEntitySystem;
using LiteEntitySystem;

namespace HereticalSolutions.Networking.Relevance.Tests
{
	/// <summary>
	/// The relevance proof harness: one LES server session and two real client
	/// sessions over loopback LiteNetLib transport, the server composed over its own
	/// entity universe (simulation domain), the server publication adapter, the
	/// per-player interest registry, and one server tick driver. The clients carry
	/// only their sessions (no projection domains): the client entity managers
	/// construct the replicated probes and apply their synced deltas, which is the
	/// delivery evidence the relevance levers are measured from. Each client owns a
	/// pawn plus controller so its player becomes active and state flows.
	/// </summary>
	public sealed class RelevanceFixture : IDisposable
	{
		/// <summary>The transport header byte both sides agree on.</summary>
		public const byte HeaderByte = 0x5A;

		/// <summary>The simulation domain id.</summary>
		public const int SimulationDomainId = 1;

		/// <summary>The replication tick rate.</summary>
		public const byte TickRate = 120;

		/// <summary>The initial probe score.</summary>
		public const int InitialScore = 7;

		/// <summary>The initial probe integrity.</summary>
		public const float InitialIntegrity = 100f;

		private EntityTypesMap<RelevanceEntities> typesMap;

		/// <summary>The server session.</summary>
		public LesServerSession Server;

		/// <summary>The server entity universe.</summary>
		public EntityUniverse ServerUniverse;

		/// <summary>The simulation world.</summary>
		public ArchECSEntityManager SimulationWorld;

		/// <summary>The simulation change tracker.</summary>
		public EntityChangeTracker SimulationTracker;

		/// <summary>The server identity map.</summary>
		public LesNetworkIdentityMap ServerIdentities;

		/// <summary>The server replication adapter.</summary>
		public LesServerReplicationAdapter ServerReplication;

		/// <summary>The per-player interest registry.</summary>
		public LesInterestManager Interest;

		/// <summary>The server tick driver.</summary>
		public LesUniverseTickDriver ServerDriver;

		/// <summary>The server universe tick counter.</summary>
		public uint ServerTick;

		/// <summary>Client A session state.</summary>
		public LesClientSession ClientA;

		/// <summary>Client B session state.</summary>
		public LesClientSession ClientB;

		/// <summary>Client A's pawn canonical reference.</summary>
		public UniverseEntityRef PawnACanonical;

		/// <summary>Client B's pawn canonical reference.</summary>
		public UniverseEntityRef PawnBCanonical;

		/// <summary>Builds the harness.</summary>
		public RelevanceFixture()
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
			typesMap = RelevanceTypes.Build();

			Server = new LesServerSession(typesMap, HeaderByte, TickRate, ServerSendRate.EqualToFPS);
			Require(Server.Start(0));

			ServerUniverse = new EntityUniverse(universeId: 1);
			SimulationWorld = new ArchECSEntityManager();
			Require(ServerUniverse.TryRegisterDomain(SimulationDomainId, SimulationWorld));

			SimulationWorld.Prototypes.TryAddPrototype(
				new PrototypeRef("probe"),
				new object[]
				{
					new RelevanceProbeStateComponent { Score = InitialScore, Integrity = InitialIntegrity },
					new RelevanceProbeTagComponent(),
				});
			SimulationWorld.Prototypes.TryAddPrototype(
				new PrototypeRef("pawn"),
				new object[] { new RelevancePawnStateComponent() });

			SimulationTracker = new EntityChangeTracker(
				SimulationWorld, EEntityChangeTrackingPolicy.ExplicitRecording);

			ServerIdentities = new LesNetworkIdentityMap(sessionEpoch: 1);
			ServerReplication = new LesServerReplicationAdapter(
				Server.EntityManager, ServerUniverse, SimulationDomainId, ServerIdentities);
			Interest = new LesInterestManager(ServerReplication);

			ServerDriver = new LesUniverseTickDriver(Server.EntityManager, ServerUniverse);
			ServerDriver.PhaseExecuted += OnServerPhase;

			ClientA = new LesClientSession(typesMap, HeaderByte);
			ClientB = new LesClientSession(typesMap, HeaderByte);

			ClientA.Connect("127.0.0.1", Server.ListenPort);
			PumpConnection(() => ClientA.IsConnected && Server.EntityManager.PlayersCount >= 1, 5.0);
			ClientB.Connect("127.0.0.1", Server.ListenPort);
			PumpConnection(() => ClientB.IsConnected && Server.EntityManager.PlayersCount >= 2, 5.0);

			Require(ClientA.IsConnected);
			Require(ClientB.IsConnected);

			PawnACanonical = SpawnPawn(Server.EntityManager.GetPlayer(1));
			PawnBCanonical = SpawnPawn(Server.EntityManager.GetPlayer(2));
		}

		private void OnServerPhase(LesTickPhase phase, uint tick)
		{
			if (phase == LesTickPhase.AfterUniversePhase)
			{
				ServerReplication.PublishChanges(SimulationTracker);
			}
		}

		private UniverseEntityRef SpawnPawn(NetPlayer player)
		{
			Require(player != null);
			var request = new SpawnRequest().WithPrototype("pawn");
			Require(ServerUniverse.TrySpawnCanonical(request, SimulationDomainId, out var canonical, out _));
			SimulationTracker.RecordEntitySpawned(GetDomainRef(canonical));
			var pawn = ServerReplication.AddNetworkEntity<RelevancePawn>(canonical, entity =>
			{
				entity.PrototypeKey.Value = RelevanceTypes.PawnPrototypeKey;
				entity.WorldX.Value = 0f;
				entity.WorldY.Value = 0f;
			});
			Require(pawn != null);
			Server.EntityManager.AddController<RelevanceController>(player, pawn, null);
			return canonical;
		}

		/// <summary>
		/// Spawns the replicated probe through the framework APIs and returns its
		/// canonical reference.
		/// </summary>
		public UniverseEntityRef SpawnProbe()
		{
			var request = new SpawnRequest().WithPrototype("probe");
			Require(ServerUniverse.TrySpawnCanonical(request, SimulationDomainId, out var canonical, out _));
			SimulationTracker.RecordEntitySpawned(GetDomainRef(canonical));
			var probe = ServerReplication.AddNetworkEntity<RelevanceProbe>(canonical, entity =>
			{
				entity.PrototypeKey.Value = RelevanceTypes.ProbePrototypeKey;
				entity.Score.Value = InitialScore;
				entity.Integrity.Value = InitialIntegrity;
			});
			Require(probe != null);
			return canonical;
		}

		/// <summary>
		/// Re-creates the probe's network object for an alive-but-unbound canonical
		/// entity (the lifecycle lever's recreate path).
		/// </summary>
		public RelevanceProbe RecreateProbeNetwork(UniverseEntityRef canonical)
		{
			return ServerReplication.AddNetworkEntity<RelevanceProbe>(canonical, entity =>
			{
				entity.PrototypeKey.Value = RelevanceTypes.ProbePrototypeKey;
				entity.Score.Value = InitialScore;
				entity.Integrity.Value = InitialIntegrity;
			});
		}

		/// <summary>
		/// Despawns the replicated probe through the framework APIs.
		/// </summary>
		public bool DespawnProbe(UniverseEntityRef canonical)
		{
			SimulationTracker.RecordEntityDespawned(GetDomainRef(canonical));
			ServerReplication.RemoveNetworkEntity(canonical);
			return ServerUniverse.TryDespawnCanonical(canonical);
		}

		/// <summary>
		/// Writes the authoritative probe state and records the change for publication.
		/// </summary>
		public void SetProbeState(UniverseEntityRef canonical, int score, float integrity)
		{
			var domainRef = GetDomainRef(canonical);
			Require(SimulationWorld.TryGetEntity(domainRef, out var descriptor));
			Require(descriptor.TryGetComponent(out RelevanceProbeStateComponent state));
			state.Score = score;
			state.Integrity = integrity;
			SimulationTracker.RecordComponentChanged<RelevanceProbeStateComponent>(domainRef);
		}

		/// <summary>
		/// The consumer probe publication handler: writes the replicated probe's
		/// synced fields from the authoritative state. Register it through the
		/// relevance service so its writes are subject to the update-interval throttle.
		/// </summary>
		public void WriteProbeState(EntityChangeRecord record, UniverseEntityRef canonical, EntityLogic networkEntity)
		{
			if (networkEntity is not RelevanceProbe probe)
			{
				return;
			}

			if (!TryGetSimulationState<RelevanceProbeStateComponent>(canonical, out var state))
			{
				return;
			}

			probe.Score.Value = state.Score;
			probe.Integrity.Value = state.Integrity;
		}

		/// <summary>
		/// Writes the authoritative probe tag state and records the change for
		/// publication through a second component type.
		/// </summary>
		public void SetProbeTagState(UniverseEntityRef canonical, int tag)
		{
			var domainRef = GetDomainRef(canonical);
			Require(SimulationWorld.TryGetEntity(domainRef, out var descriptor));
			Require(descriptor.TryGetComponent(out RelevanceProbeTagComponent tagComponent));
			tagComponent.Tag = tag;
			SimulationTracker.RecordComponentChanged<RelevanceProbeTagComponent>(domainRef);
		}

		/// <summary>
		/// The second component type's publication handler: writes the replicated
		/// probe's tag field from the authoritative tag state. Register it through
		/// the relevance service so its writes are subject to the same throttle.
		/// </summary>
		public void WriteProbeTagState(EntityChangeRecord record, UniverseEntityRef canonical, EntityLogic networkEntity)
		{
			if (networkEntity is not RelevanceProbe probe)
			{
				return;
			}

			if (!TryGetSimulationState<RelevanceProbeTagComponent>(canonical, out var tagComponent))
			{
				return;
			}

			probe.TagValue.Value = tagComponent.Tag;
		}

		/// <summary>
		/// Resolves the simulation-domain entity reference of a canonical entity.
		/// </summary>
		public EntityRef GetDomainRef(UniverseEntityRef canonical)
		{
			Require(ServerUniverse.TryGetMembership(canonical, SimulationDomainId, out var membership));
			return membership.DomainRef;
		}

		private bool TryGetSimulationState<T>(UniverseEntityRef canonical, out T state)
		{
			state = default;
			if (!ServerUniverse.TryGetMembership(canonical, SimulationDomainId, out var membership))
			{
				return false;
			}

			if (!SimulationWorld.TryGetEntity(membership.DomainRef, out var descriptor))
			{
				return false;
			}

			return descriptor.TryGetComponent(out state);
		}

		/// <summary>
		/// Returns the bound server probe network object for a canonical entity, or
		/// null when it is unbound (destroyed) — the lifecycle lever's server-side
		/// observation point.
		/// </summary>
		public RelevanceProbe GetServerProbe(UniverseEntityRef canonical)
		{
			if (!ServerIdentities.TryGetKey(canonical, out var key))
			{
				return null;
			}

			if (!ServerReplication.TryGetNetworkEntity(key, out var entity))
			{
				return null;
			}

			return entity as RelevanceProbe;
		}

		/// <summary>
		/// Returns the first live probe network object on a client, or null.
		/// </summary>
		public RelevanceProbe GetClientProbe(LesClientSession client)
		{
			foreach (var probe in client.EntityManager.GetEntities<RelevanceProbe>())
			{
				if (!probe.IsDestroyed)
				{
					return probe;
				}
			}

			return null;
		}

		/// <summary>
		/// Returns all probe network objects on a client (live and destroyed), for
		/// observing lifecycle destroy/recreate.
		/// </summary>
		public List<RelevanceProbe> GetClientProbes(LesClientSession client)
		{
			var probes = new List<RelevanceProbe>();
			foreach (var probe in client.EntityManager.GetEntities<RelevanceProbe>())
			{
				probes.Add(probe);
			}

			return probes;
		}

		/// <summary>
		/// Returns the connected server player for a client (by connection order).
		/// </summary>
		public NetPlayer GetPlayer(LesClientSession client)
			=> ReferenceEquals(client, ClientA)
				? Server.EntityManager.GetPlayer(1)
				: Server.EntityManager.GetPlayer(2);

		/// <summary>
		/// Runs one stepped iteration: transport poll, then the server driver, then
		/// each client (transport poll + session update).
		/// </summary>
		public void StepOnce()
		{
			ServerTick++;
			Server.PollTransport();
			ServerDriver.RunTick(ServerTick);
			StepClient(ClientA);
			StepClient(ClientB);
		}

		private void StepClient(LesClientSession client)
		{
			client.PollTransport();
			client.Update();
		}

		/// <summary>
		/// Steps the harness for the given wall-clock duration.
		/// </summary>
		public void PumpSeconds(double seconds)
		{
			var stopwatch = Stopwatch.StartNew();
			while (stopwatch.Elapsed.TotalSeconds < seconds)
			{
				StepOnce();
				Thread.Sleep(1);
			}
		}

		/// <summary>
		/// Steps the harness until the condition holds or the timeout elapses.
		/// </summary>
		public bool PumpUntil(Func<bool> condition, double timeoutSeconds = 5.0)
		{
			var stopwatch = Stopwatch.StartNew();
			while (stopwatch.Elapsed.TotalSeconds < timeoutSeconds)
			{
				StepOnce();
				if (condition())
				{
					return true;
				}

				Thread.Sleep(1);
			}

			return condition();
		}

		private void PumpConnection(Func<bool> condition, double timeoutSeconds)
		{
			var stopwatch = Stopwatch.StartNew();
			while (stopwatch.Elapsed.TotalSeconds < timeoutSeconds)
			{
				Server.Update();
				ClientA.Update();
				ClientB.Update();
				if (condition())
{
					return;
				}

				Thread.Sleep(1);
			}
		}

		private static void Require(bool condition)
		{
			if (!condition)
			{
				throw new InvalidOperationException("Harness precondition failed.");
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			ClientA?.Dispose();
			ClientB?.Dispose();
			Server?.Dispose();
			ServerUniverse?.Dispose();
		}
	}
}