using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// The proof-of-integration harness: one LES server session and two real client
	/// sessions over loopback LiteNetLib transport, each side composed over its own
	/// entity universe (server: simulation domain; clients: projection domains), the
	/// server publication adapter, the per-client projection adapters, and one tick
	/// driver per side. The harness owns the game content wiring: prototypes, the
	/// input validation rules, the replication schema handlers, and the observation
	/// logs the ordering/threading findings are measured from.
	/// </summary>
	public sealed class LesIntegrationFixture : IDisposable
	{
		/// <summary>The protocol header byte shared by server and clients.</summary>
		public const byte HeaderByte = 0x5A;

		/// <summary>The simulation (authoritative) domain id.</summary>
		public const int SimulationDomainId = 1;

		/// <summary>The projection domain id on each client.</summary>
		public const int ProjectionDomainId = 1;

		/// <summary>The logic tick rate driving the proof.</summary>
		public const byte TickRate = 120;

		/// <summary>The per-tick displacement step for valid input.</summary>
		public const float MoveStep = 0.25f;

		/// <summary>The inclusive per-axis move magnitude cap; beyond it input is rejected.</summary>
		public const float MoveCap = 1.0f;

		/// <summary>The authoritative initial probe score.</summary>
		public const int InitialScore = 7;

		/// <summary>The authoritative initial probe integrity.</summary>
		public const float InitialIntegrity = 100f;

		/// <summary>The accepted probe action code.</summary>
		public const int AcceptedActionCode = 1;

		/// <summary>The rejected probe action code.</summary>
		public const int RejectedActionCode = 99;

		private EntityTypesMap<ProbeEntities> typesMap;

		/// <summary>The server session and its composition.</summary>
		public LesServerSession Server;
		public EntityUniverse ServerUniverse;
		public ArchECSEntityManager SimulationWorld;
		public EntityChangeTracker SimulationTracker;
		public LesNetworkIdentityMap ServerIdentities;
		public LesServerReplicationAdapter ServerReplication;
		public LesUniverseTickDriver ServerDriver;
		public uint ServerTick;

		/// <summary>The server-side per-player interest registry.</summary>
		public LesInterestManager Interest;

		/// <summary>The first client (player id 1 by connection order).</summary>
		public LesClientState ClientA;

		/// <summary>The second client (player id 2 by connection order).</summary>
		public LesClientState ClientB;

		/// <summary>The canonical reference of client A's default owned pawn.</summary>
		public UniverseEntityRef PawnACanonical;

		/// <summary>The canonical reference of client B's default owned pawn.</summary>
		public UniverseEntityRef PawnBCanonical;

		/// <summary>The count of validated inputs applied to authoritative state.</summary>
		public int AppliedInputCount;

		/// <summary>The count of inputs rejected by validation.</summary>
		public int RejectedInputCount;

		/// <summary>The count of accepted server requests.</summary>
		public int RequestAcceptedCount;

		/// <summary>The count of rejected server requests.</summary>
		public int RequestRejectedCount;

		/// <summary>The server-side observation log (sequence-ordered events).</summary>
		public readonly List<string> ServerOrderLog = new List<string>();

		/// <summary>The managed thread ids observed inside replication callbacks.</summary>
		public readonly List<int> ObservedThreadIds = new List<int>();

		/// <summary>The replicated scores observed inside constructed callbacks.</summary>
		public readonly List<int> ProbeScoresAtConstruction = new List<int>();

		private int orderSequence;
		private ushort lastTranslatedTick;
		private bool hasTranslatedOnce;
		private readonly bool predictionEnabled;
		private readonly Dictionary<int, bool> lastFireByController = new Dictionary<int, bool>();

		/// <summary>One client side of the proof: session, universe, projection, driver.</summary>
		public sealed class LesClientState
		{
			/// <summary>The harness label.</summary>
			public string Name;

			/// <summary>The client session.</summary>
			public LesClientSession Session;

			/// <summary>The client-side universe.</summary>
			public EntityUniverse Universe;

			/// <summary>The projection world.</summary>
			public ArchECSEntityManager ProjectionWorld;

			/// <summary>The session-scoped identity map.</summary>
			public LesNetworkIdentityMap Identities;

			/// <summary>The projection adapter; null until <see cref="LesIntegrationFixture.WireClients"/>.</summary>
			public LesClientProjectionAdapter Projection;

			/// <summary>The client tick driver; null until <see cref="LesIntegrationFixture.WireClients"/>.</summary>
			public LesUniverseTickDriver Driver;

			/// <summary>The client universe tick counter.</summary>
			public uint Tick;

			/// <summary>The observed request results (action code, server verdict).</summary>
			public readonly List<(int ActionCode, bool Result)> RequestResults =
				new List<(int, bool)>();

			/// <summary>The count of constructed probes.</summary>
			public int ConstructedProbeCount;

			/// <summary>The count of constructed pawns.</summary>
			public int ConstructedPawnCount;

			/// <summary>The count of locally predicted pulse markers projected.</summary>
			public int ConstructedMarkerCount;
		}

		/// <summary>
		/// Builds the harness: starts the server on an ephemeral loopback port,
		/// connects both clients sequentially, wires the projection adapters, and
		/// spawns the default topology — one owned pawn and controller per client
		/// (the slice's pawn requirement; the controllers' default input keeps both
		/// players active so state flows). Call <see cref="SpawnProbe"/> for the
		/// replicated entity.
		/// </summary>
		public LesIntegrationFixture()
			: this(predictionEnabled: false)
		{
		}

		/// <summary>
		/// Builds the harness with the prediction composition enabled: the default
		/// owned pawns predict locally, the predicted-marker projection is wired,
		/// and the fire-edge translation spawns authoritative markers.
		/// </summary>
		/// <param name="predictionEnabled">Whether the prediction composition is on.</param>
		public LesIntegrationFixture(bool predictionEnabled)
		{
			this.predictionEnabled = predictionEnabled;
			try
			{
				Construct();
			}
			catch
			{
				// A partially constructed fixture must not leak its transport
				// sockets into the next test.
				Dispose();
				throw;
			}
		}

		private void Construct()
		{
			typesMap = ProbeTypes.Build();

			Server = new LesServerSession(
				typesMap, HeaderByte, TickRate, ServerSendRate.EqualToFPS);
			Require(Server.Start(0));

			ServerUniverse = new EntityUniverse(universeId: 1);
			SimulationWorld = new ArchECSEntityManager(defaultPolicies: ProbeDefaultPolicies.Create());
			Require(ServerUniverse.TryRegisterDomain(SimulationDomainId, SimulationWorld));

			SimulationWorld.Prototypes.TryAddPrototype(
				new PrototypeRef("probe"),
				new object[] { new ProbeStateComponent { Score = InitialScore, Integrity = InitialIntegrity } });
			SimulationWorld.Prototypes.TryAddPrototype(
				new PrototypeRef("pawn"),
				new object[] { new PawnStateComponent() });
			SimulationWorld.Prototypes.TryAddPrototype(
				new PrototypeRef("marker"),
				new object[] { new PulseMarkerComponent() });

			SimulationTracker = new EntityChangeTracker(
				SimulationWorld, EEntityChangeTrackingPolicy.ExplicitRecording);

			ServerIdentities = new LesNetworkIdentityMap(sessionEpoch: 1);
			ServerReplication = new LesServerReplicationAdapter(
				Server.EntityManager, ServerUniverse, SimulationDomainId, ServerIdentities);
			Interest = new LesInterestManager(ServerReplication);

			ServerReplication.RegisterChangeHandler<ProbeStateComponent>(OnProbeStatePublished);
			ServerReplication.RegisterChangeHandler<PawnStateComponent>(OnPawnStatePublished);
			ServerReplication.RegisterEntityRecordHandler(OnEntityRecord);

			ServerDriver = new LesUniverseTickDriver(Server.EntityManager, ServerUniverse);
			ServerDriver.PhaseExecuted += OnServerPhase;

			ClientA = CreateClient("A", sessionEpoch: 2);
			ClientB = CreateClient("B", sessionEpoch: 3);

			ClientA.Session.Connect("127.0.0.1", Server.ListenPort);
			// Wait for BOTH sides: the server registering the player can precede the
			// client polling its connected event, so the server-side count alone is
			// a race against the client session state.
			PumpConnection(
				() => ClientA.Session.IsConnected && Server.EntityManager.PlayersCount >= 1, 5.0);
			ClientB.Session.Connect("127.0.0.1", Server.ListenPort);
			PumpConnection(
				() => ClientB.Session.IsConnected && Server.EntityManager.PlayersCount >= 2, 5.0);

			Require(ClientA.Session.IsConnected);
			Require(ClientB.Session.IsConnected);

			WireClients();
			PawnACanonical = SpawnPawn(ClientA, 1, predictionEnabled);
			PawnBCanonical = SpawnPawn(ClientB, 2, predictionEnabled);
		}

		private LesClientState CreateClient(string name, long sessionEpoch)
		{
			var state = new LesClientState { Name = name };
			state.Session = new LesClientSession(typesMap, HeaderByte);

			state.Universe = new EntityUniverse(universeId: 2);
			state.ProjectionWorld = new ArchECSEntityManager(defaultPolicies: ProbeDefaultPolicies.Create());
			Require(state.Universe.TryRegisterDomain(ProjectionDomainId, state.ProjectionWorld));

			state.ProjectionWorld.Prototypes.TryAddPrototype(
				new PrototypeRef("probe"),
				new object[] { new ProbeStateComponent() });
			state.ProjectionWorld.Prototypes.TryAddPrototype(
				new PrototypeRef("pawn"),
				new object[] { new PawnStateComponent() });
			state.ProjectionWorld.Prototypes.TryAddPrototype(
				new PrototypeRef("marker"),
				new object[] { new PulseMarkerComponent() });

			state.Identities = new LesNetworkIdentityMap(sessionEpoch);
			return state;
		}

		/// <summary>
		/// Finishes client wiring: creates the projection adapters and tick drivers,
		/// registers the projection contexts, and subscribes the projection
		/// adapters. Called by the constructor before the default topology spawns.
		/// </summary>
		public void WireClients()
		{
			WireClient(ClientA);
			WireClient(ClientB);
		}

		private void WireClient(LesClientState state)
		{
			Require(state.Session.EntityManager != null);

			state.Projection = new LesClientProjectionAdapter(
				state.Session.EntityManager, state.Universe, ProjectionDomainId, state.Identities);
			state.Driver = new LesUniverseTickDriver(state.Session.EntityManager, state.Universe);

			LesProbeProjection.Register(
				state.Session.EntityManager, state.Projection, state.Universe,
				state.ProjectionWorld, ProjectionDomainId);

			state.Projection.RegisterPrototype(
				ProbeTypes.ProbePrototypeKey, new PrototypeRef("probe"));
			state.Projection.RegisterPrototype(
				ProbeTypes.PawnPrototypeKey, new PrototypeRef("pawn"));
			state.Projection.RegisterPrototype(
				ProbeTypes.MarkerPrototypeKey, new PrototypeRef("marker"));

			state.Projection.SubscribeToProjections<ReplicatedProbe>(
				probe => probe.PrototypeKey.Value,
				(probe, canonical) =>
				{
					state.ConstructedProbeCount++;
					ObservedThreadIds.Add(Environment.CurrentManagedThreadId);
					ProbeScoresAtConstruction.Add(probe.Score.Value);
					WriteProjectedProbeState(state, probe);
				});

			state.Projection.SubscribeToProjections<ProbePawn>(
				pawn => pawn.PrototypeKey.Value,
				(pawn, canonical) =>
				{
					state.ConstructedPawnCount++;
					ObservedThreadIds.Add(Environment.CurrentManagedThreadId);
					WriteProjectedPawnState(state, pawn);
				});

			state.Projection.SubscribeToPredictedProjections<PredictedPulseMarker>(
				marker => marker.PrototypeKey.Value,
				(marker, canonical) => state.ConstructedMarkerCount++);
		}

		private void WriteProjectedProbeState(LesClientState state, ReplicatedProbe probe)
		{
			if (!state.Projection.TryResolveCanonical(probe, out var canonical))
				return;

			if (!state.Universe.TryGetMembership(canonical, ProjectionDomainId, out var membership))
				return;

			if (!state.ProjectionWorld.TryGetEntity(membership.DomainRef, out var descriptor))
				return;

			if (descriptor.TryGetComponent(out ProbeStateComponent projected))
			{
				projected.Score = probe.Score.Value;
				projected.Integrity = probe.Integrity.Value;
			}
		}

		private void WriteProjectedPawnState(LesClientState state, ProbePawn pawn)
		{
			if (!state.Projection.TryResolveCanonical(pawn, out var canonical))
				return;

			if (!state.Universe.TryGetMembership(canonical, ProjectionDomainId, out var membership))
				return;

			if (!state.ProjectionWorld.TryGetEntity(membership.DomainRef, out var descriptor))
				return;

			if (descriptor.TryGetComponent(out PawnStateComponent projected))
			{
				projected.X = pawn.WorldX.Value;
				projected.Y = pawn.WorldY.Value;
			}
		}

		private void OnServerPhase(LesTickPhase phase, uint tick)
		{
			switch (phase)
			{
				case LesTickPhase.BeforeUniversePhase:
					TranslateInputs();
					if (predictionEnabled)
						TranslateFireEdges();
					break;
				case LesTickPhase.AfterUniversePhase:
					ServerReplication.PublishChanges(SimulationTracker);
					break;
			}
		}

		private void TranslateFireEdges()
		{
			foreach (var controller in Server.EntityManager.GetEntities<ProbeController>())
			{
				bool fire = controller.CurrentInput.Fire;
				lastFireByController.TryGetValue(controller.Id, out bool previous);
				lastFireByController[controller.Id] = fire;

				if (!fire || previous)
					continue;

				var pawn = controller.GetControlledEntity<ProbePawn>();
				if (pawn == null)
					continue;

				SpawnServerMarkerForPawn(pawn);
			}
		}

		private void OnProbeStatePublished(
			EntityChangeRecord record, UniverseEntityRef canonical, EntityLogic networkEntity)
		{
			var probe = (ReplicatedProbe)networkEntity;
			if (TryGetSimulationState<ProbeStateComponent>(canonical, out var state))
			{
				probe.Score.Value = state.Score;
				probe.Integrity.Value = state.Integrity;
			}
		}

		private void OnPawnStatePublished(
			EntityChangeRecord record, UniverseEntityRef canonical, EntityLogic networkEntity)
		{
			var pawn = (ProbePawn)networkEntity;
			if (TryGetSimulationState<PawnStateComponent>(canonical, out var state))
			{
				pawn.WorldX.Value = state.X;
				pawn.WorldY.Value = state.Y;
			}
		}

		private void OnEntityRecord(EntityChangeRecord record, UniverseEntityRef canonical)
		{
			ServerOrderLog.Add($"{NextSequence()}:entity-record:{record.Kind}@{canonical}");
			ObservedThreadIds.Add(Environment.CurrentManagedThreadId);
		}

		private void TranslateInputs()
		{
			// Input is per logic tick: translate only when the manager's logic tick
			// has advanced since the last translation. A driver step that contains no
			// new logic tick must not re-apply the same input, and a driver step
			// containing several logic ticks coalesces to the latest input (recorded
			// finding: per-logic-tick application requires phase-per-logic-tick
			// composition).
			ushort currentTick = Server.EntityManager.Tick;
			if (hasTranslatedOnce && currentTick == lastTranslatedTick)
				return;
			hasTranslatedOnce = true;
			lastTranslatedTick = currentTick;

			foreach (var controller in Server.EntityManager.GetEntities<ProbeController>())
			{
				var input = controller.CurrentInput;
				bool valid =
					float.IsFinite(input.MoveX) &&
					float.IsFinite(input.MoveY) &&
					Math.Abs(input.MoveX) <= MoveCap &&
					Math.Abs(input.MoveY) <= MoveCap;

				if (!valid)
				{
					RejectedInputCount++;
					ServerOrderLog.Add($"{NextSequence()}:input-rejected");
					continue;
				}

				var pawn = controller.GetControlledEntity<ProbePawn>();
				if (pawn == null)
					continue;

				var key = new LesNetworkEntityKey(pawn.Id, pawn.Version);
				if (!ServerIdentities.TryResolveCanonical(key, out var canonical))
					continue;

				if (!TryGetSimulationState<PawnStateComponent>(canonical, out var state))
					continue;

				var domainRef = GetDomainRef(canonical);
				state.X += input.MoveX * MoveStep;
				state.Y += input.MoveY * MoveStep;
				SimulationTracker.RecordComponentChanged<PawnStateComponent>(domainRef);
				AppliedInputCount++;
				ServerOrderLog.Add($"{NextSequence()}:input-applied");
			}
		}

		private bool TryGetSimulationState<T>(UniverseEntityRef canonical, out T state)
		{
			state = default;
			if (!ServerUniverse.TryGetMembership(canonical, SimulationDomainId, out var membership))
				return false;

			if (!SimulationWorld.TryGetEntity(membership.DomainRef, out var descriptor))
				return false;

			return descriptor.TryGetComponent(out state);
		}

		private int NextSequence() => orderSequence++;

		/// <summary>
		/// Spawns the replicated probe through the framework APIs and binds its
		/// network object; returns the canonical reference.
		/// </summary>
		public UniverseEntityRef SpawnProbe()
		{
			var request = new SpawnRequest().WithPrototype("probe");
			Require(ServerUniverse.TrySpawnCanonical(request, SimulationDomainId, out var canonical, out var error));

			SimulationTracker.RecordEntitySpawned(GetDomainRef(canonical));
			var probe = ServerReplication.AddNetworkEntity<ReplicatedProbe>(canonical, entity =>
			{
				entity.PrototypeKey.Value = ProbeTypes.ProbePrototypeKey;
				entity.Score.Value = InitialScore;
				entity.Integrity.Value = InitialIntegrity;
			});

			Require(probe != null);
			return canonical;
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
		/// Spawns an owned pawn for a client and attaches its controller with the
		/// request handler; returns the canonical reference. When
		/// <paramref name="predictsLocally"/> is set, the pawn applies its
		/// controller's current input locally (prediction) on the owner client.
		/// </summary>
		public UniverseEntityRef SpawnPawn(LesClientState client, byte playerId, bool predictsLocally = false)
		{
			var player = Server.EntityManager.GetPlayer(playerId);
			Require(player != null);

			var request = new SpawnRequest().WithPrototype("pawn");
			Require(ServerUniverse.TrySpawnCanonical(request, SimulationDomainId, out var canonical, out var error));

			SimulationTracker.RecordEntitySpawned(GetDomainRef(canonical));
			var pawn = ServerReplication.AddNetworkEntity<ProbePawn>(canonical, entity =>
			{
				entity.PrototypeKey.Value = ProbeTypes.PawnPrototypeKey;
				entity.WorldX.Value = 0f;
				entity.WorldY.Value = 0f;
				entity.PredictsLocally.Value = predictsLocally;
			});

			Require(pawn != null);

			Server.EntityManager.AddController<ProbeController>(
				player, pawn, controller =>
				{
					controller.ServerRequestHandler = HandleRequest;
				});

			return canonical;
		}

		/// <summary>
		/// Despawns an owned pawn through the framework APIs.
		/// </summary>
		public bool DespawnPawn(UniverseEntityRef canonical)
		{
			SimulationTracker.RecordEntityDespawned(GetDomainRef(canonical));
			ServerReplication.RemoveNetworkEntity(canonical);
			return ServerUniverse.TryDespawnCanonical(canonical);
		}

		/// <summary>
		/// Returns the first live probe network object on the server, or null.
		/// </summary>
		public ReplicatedProbe GetServerProbe()
		{
			foreach (var probe in Server.EntityManager.GetEntities<ReplicatedProbe>())
				return probe;

			return null;
		}

		/// <summary>
		/// Returns the server network object bound to a canonical entity, or null.
		/// </summary>
		public T GetServerEntity<T>(UniverseEntityRef canonical) where T : EntityLogic
		{
			if (!ServerIdentities.TryGetKey(canonical, out var key))
				return null;

			return Server.EntityManager.TryGetEntityById<T>(
				new EntitySharedReference(key.EntityId, key.Version), out var entity)
				? entity
				: null;
		}

		/// <summary>
		/// Returns the first live pawn network object on the server, or null.
		/// </summary>
		public ProbePawn GetServerPawn()
		{
			foreach (var pawn in Server.EntityManager.GetEntities<ProbePawn>())
				return pawn;

			return null;
		}

		/// <summary>
		/// Sends the given input from a client's controller every stepped iteration
		/// for the given wall-clock duration.
		/// </summary>
		public void SendInput(LesClientState client, float moveX, float moveY, bool fire, double seconds)
		{
			var stopwatch = Stopwatch.StartNew();
			while (stopwatch.Elapsed.TotalSeconds < seconds)
			{
				var controller = GetClientController(client);
				controller?.SetInput(moveX, moveY, fire);
				StepOnce();
				Thread.Sleep(1);
			}
		}

		private bool HandleRequest(ProbeActionRequest request)
		{
			ServerOrderLog.Add(
				$"{NextSequence()}:request:{request.ActionCode}@les-tick-{Server.EntityManager.Tick}");
			ObservedThreadIds.Add(Environment.CurrentManagedThreadId);

			bool accepted = request.ActionCode == AcceptedActionCode;
			if (accepted)
				RequestAcceptedCount++;
			else
				RequestRejectedCount++;

			return accepted;
		}

		/// <summary>
		/// Resolves the simulation-domain entity reference of a canonical entity.
		/// </summary>
		public EntityRef GetDomainRef(UniverseEntityRef canonical)
		{
			Require(ServerUniverse.TryGetMembership(canonical, SimulationDomainId, out var membership));
			return membership.DomainRef;
		}

		/// <summary>
		/// Writes the authoritative probe state and records the change for publication.
		/// </summary>
		public void SetProbeState(UniverseEntityRef canonical, int score, float integrity)
		{
			var domainRef = GetDomainRef(canonical);
			Require(SimulationWorld.TryGetEntity(domainRef, out var descriptor));
			Require(descriptor.TryGetComponent(out ProbeStateComponent state));

			state.Score = score;
			state.Integrity = integrity;
			SimulationTracker.RecordComponentChanged<ProbeStateComponent>(domainRef);
		}

		/// <summary>
		/// Returns the first live probe network object on a client, or null.
		/// </summary>
		public ReplicatedProbe GetClientProbe(LesClientState state)
		{
			foreach (var probe in state.Session.EntityManager.GetEntities<ReplicatedProbe>())
				return probe;

			return null;
		}

		/// <summary>
		/// Returns the pawn this client owns, or null.
		/// </summary>
		public ProbePawn GetClientPawn(LesClientState state)
		{
			foreach (var pawn in state.Session.EntityManager.GetEntities<ProbePawn>())
				if (pawn.IsLocalControlled)
					return pawn;

			return null;
		}

		/// <summary>
		/// Returns the controller this client owns, or null.
		/// </summary>
		public ProbeController GetClientController(LesClientState state)
		{
			foreach (var controller in state.Session.EntityManager.GetEntities<ProbeController>())
				if (controller.IsLocalControlled)
					return controller;

			return null;
		}

		/// <summary>
		/// Writes the authoritative pawn state and records the change for
		/// publication.
		/// </summary>
		public void SetPawnState(UniverseEntityRef canonical, float x, float y)
		{
			var domainRef = GetDomainRef(canonical);
			Require(SimulationWorld.TryGetEntity(domainRef, out var descriptor));
			Require(descriptor.TryGetComponent(out PawnStateComponent state));

			state.X = x;
			state.Y = y;
			SimulationTracker.RecordComponentChanged<PawnStateComponent>(domainRef);
		}

		/// <summary>
		/// Returns the connected server player for a client (by connection order).
		/// </summary>
		public NetPlayer GetPlayer(LesClientState client)
			=> ReferenceEquals(client, ClientA)
				? Server.EntityManager.GetPlayer(1)
				: Server.EntityManager.GetPlayer(2);

		/// <summary>
		/// Returns the server pawn bound to a client's canonical pawn, or null.
		/// </summary>
		public ProbePawn GetServerPawnFor(LesClientState client)
		{
			var canonical = ReferenceEquals(client, ClientA) ? PawnACanonical : PawnBCanonical;
			return GetServerEntity<ProbePawn>(canonical);
		}

		/// <summary>
		/// Spawns the authoritative pulse marker for a server pawn through the
		/// predicted-entity path, bound to a fresh canonical marker entity.
		/// </summary>
		public UniverseEntityRef SpawnServerMarkerForPawn(ProbePawn pawn)
		{
			Require(pawn != null);

			var request = new SpawnRequest().WithPrototype("marker");
			Require(ServerUniverse.TrySpawnCanonical(request, SimulationDomainId, out var canonical, out var error));

			SimulationTracker.RecordEntitySpawned(GetDomainRef(canonical));
			var marker = pawn.SpawnPulseMarker();
			Require(marker != null);
			Require(ServerReplication.TryBind(canonical, marker));
			return canonical;
		}

		/// <summary>
		/// Despawns the authoritative pulse marker through the framework APIs.
		/// </summary>
		public bool DespawnServerMarker(UniverseEntityRef markerCanonical)
		{
			SimulationTracker.RecordEntityDespawned(GetDomainRef(markerCanonical));
			ServerReplication.RemoveNetworkEntity(markerCanonical);
			return ServerUniverse.TryDespawnCanonical(markerCanonical);
		}

		/// <summary>
		/// Predicts a pulse marker on a client through the pawn's predicted-entity
		/// path; returns the local predicted marker, or null.
		/// </summary>
		public PredictedPulseMarker PredictMarker(LesClientState client)
		{
			var pawn = GetClientPawn(client);
			Require(pawn != null);
			return pawn.SpawnPulseMarker();
		}

		/// <summary>
		/// Returns the live pulse marker network objects on a client.
		/// </summary>
		public List<PredictedPulseMarker> GetClientMarkers(LesClientState client)
		{
			var markers = new List<PredictedPulseMarker>();
			foreach (var marker in client.Session.EntityManager.GetEntities<PredictedPulseMarker>())
				if (!marker.IsDestroyed)
					markers.Add(marker);

			return markers;
		}

		/// <summary>
		/// Steps only one client (transport poll + driver), leaving the server
		/// unstepped: the client predicts without any server round-trip.
		/// </summary>
		public void StepClientOnly(LesClientState client)
		{
			client.Session.PollTransport();
			if (client.Driver != null)
			{
				client.Tick++;
				client.Driver.RunTick(client.Tick);
			}
			else
			{
				client.Session.Update();
			}
		}

		/// <summary>
		/// Steps one client until the condition holds or the timeout elapses,
		/// leaving the server unstepped.
		/// </summary>
		public bool PumpClientUntil(LesClientState client, Func<bool> condition, double timeoutSeconds = 5.0)
		{
			var stopwatch = Stopwatch.StartNew();
			while (stopwatch.Elapsed.TotalSeconds < timeoutSeconds)
			{
				StepClientOnly(client);
				if (condition())
					return true;
				Thread.Sleep(1);
			}

			return condition();
		}

		/// <summary>
		/// Runs one stepped iteration: transport poll, then the server driver, then
		/// each client (transport poll + driver, or a raw session update before
		/// <see cref="WireClients"/>).
		/// </summary>
		public void StepOnce()
		{
			ServerTick++;
			Server.PollTransport();
			ServerDriver.RunTick(ServerTick);

			StepClient(ClientA);
			StepClient(ClientB);
		}

		private void StepClient(LesClientState state)
		{
			state.Session.PollTransport();
			if (state.Driver != null)
			{
				state.Tick++;
				state.Driver.RunTick(state.Tick);
			}
			else
			{
				state.Session.Update();
			}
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
					return true;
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

		/// <inheritdoc/>
		public void Dispose()
		{
			LesProbeProjection.Clear();
			ClientA?.Session?.Dispose();
			ClientB?.Session?.Dispose();
			Server?.Dispose();
			ServerUniverse?.Dispose();
			ClientA?.Universe?.Dispose();
			ClientB?.Universe?.Dispose();
		}
	}
}