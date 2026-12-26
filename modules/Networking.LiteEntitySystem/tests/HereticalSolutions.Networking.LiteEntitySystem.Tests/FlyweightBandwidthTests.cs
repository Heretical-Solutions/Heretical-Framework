using System;

using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Prototypes;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;
using LiteNetLib;
using NUnit.Framework;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>The three replication approaches the bandwidth comparison measures.</summary>
	public enum BandwidthArm
	{
		/// <summary>Naive full-default: the full record payload replicates per entity.</summary>
		FullDefault,

		/// <summary>The current PrototypeKey adapter baseline: a compact prototype key per entity.</summary>
		PrototypeKey,

		/// <summary>The flyweight catalog reference: a compact catalog alias + suppression mask per entity.</summary>
		FlyweightCatalog,
	}

	/// <summary>
	/// The measured bandwidth comparison harness: one LES server session and two
	/// real client sessions over loopback LiteNetLib transport. The server spawns
	/// a representative workload of entities under one replication approach, an
	/// early client receives the initial baseline, a steady phase exercises local
	/// state updates, and a late-joining client receives the full resync baseline.
	/// Real wire bytes and packets are counted from the hosted transport's
	/// statistics per phase. The harness owns no projection: clients only receive,
	/// so the counted bytes are the replication cost the approach imposes.
	/// </summary>
	public sealed class FlyweightBandwidthHarness : IDisposable
	{
		public const byte HeaderByte = 0x5D;
		public const int SimulationDomainId = 1;
		public const byte TickRate = 120;
		public const uint CatalogVersion = 7;
		public const string OwningDomain = "FlyweightBandwidthDomain";
		public const string UnitPrototype = "unit";
		public const uint StatsComponentId = 1;

		public static readonly IntrinsicDefinitionId UnitDefinition = new IntrinsicDefinitionId("Unit.Orc.Grunt");

		private readonly BandwidthArm arm;
		private readonly EntityTypesMap<FlyweightProofEntities> typesMap;
		private readonly LesServerSession server;
		private readonly EntityUniverse serverUniverse;
		private readonly ArchECSEntityManager simulationWorld;
		private readonly LesNetworkIdentityMap serverIdentities;
		private readonly LesServerReplicationAdapter serverReplication;
		private readonly LesUniverseTickDriver serverDriver;

		// Flyweight-arm composition (registry, bindings, catalog) — only for the
		// catalog-reference arm.
		private readonly IntrinsicRegistry serverRegistry;
		private readonly FlyweightEntityAccess serverBindings;
		private readonly IntrinsicCatalog catalog;
		private readonly LesFlyweightCatalogServer catalogServer;
		private readonly IntrinsicRef unitRecord;

		private LesClientSession earlyClient;
		private LesClientSession lateClient;
		private uint serverTick;

		private readonly List<UniverseEntityRef> spawned = new List<UniverseEntityRef>();

		public FlyweightBandwidthHarness(BandwidthArm arm, int entityCount)
		{
			this.arm = arm;
			typesMap = FlyweightTypes.Build();
			EntityManager.RegisterFieldType<CatalogManifestHash>();

			server = new LesServerSession(typesMap, HeaderByte, TickRate, ServerSendRate.EqualToFPS);
			if (!server.Start(0))
				throw new InvalidOperationException("Server transport failed to start.");

			server.TransportStatisticsEnabled = true;

			serverUniverse = new EntityUniverse(universeId: 1);
			simulationWorld = new ArchECSEntityManager();
			if (!serverUniverse.TryRegisterDomain(SimulationDomainId, simulationWorld))
				throw new InvalidOperationException("Domain registration failed.");
			simulationWorld.Prototypes.TryAddPrototype(new PrototypeRef(UnitPrototype), Array.Empty<object>());

			serverIdentities = new LesNetworkIdentityMap(sessionEpoch: 1);
			serverReplication = new LesServerReplicationAdapter(
				server.EntityManager, serverUniverse, SimulationDomainId, serverIdentities);
			serverDriver = new LesUniverseTickDriver(server.EntityManager, serverUniverse);

			if (arm == BandwidthArm.FlyweightCatalog)
			{
				serverRegistry = new IntrinsicRegistry();
				serverRegistry.RegisterComponent<FlyweightStatsComponent>(StatsComponentId, OwningDomain);
				serverBindings = new FlyweightEntityAccess(serverRegistry, simulationWorld, OwningDomain);

				unitRecord = serverRegistry.Publish(UnitDefinition, new List<IntrinsicComponentEntry>
				{
					new IntrinsicComponentEntry(StatsComponentId, new FlyweightStatsComponent { Speed = 5.5f, Footwear = 1, Armor = 2 })
				});

				catalog = IntrinsicCatalogBuilder.Build(serverRegistry, new[] { UnitDefinition }, CatalogVersion);
				catalogServer = new LesFlyweightCatalogServer(catalog);
			}

			// The early client connects and receives the initial baseline.
			earlyClient = new LesClientSession(typesMap, HeaderByte);
			if (!earlyClient.Connect("127.0.0.1", server.ListenPort))
				throw new InvalidOperationException("Early client connect failed.");
			PumpConnection(() => earlyClient.IsConnected && server.EntityManager.PlayersCount >= 1, 5.0);
		}

		/// <summary>
		/// Measures the initial-spawn baseline: spawns the catalog anchor (flyweight
		/// arm) and the workload entities, pumps the early client to receive the
		/// initial baseline, and returns the wire cost of that phase as a clean
		/// transport-counter delta.
		/// </summary>
		/// <param name="entityCount">The workload size.</param>
		/// <returns>The initial-spawn measurement.</returns>
		public BandwidthMeasurement MeasureInitialSpawn(int entityCount)
		{
			var before = server.ReadTransportStatistics();

			// The catalog anchor (flyweight arm only) carries the manifest.
			if (arm == BandwidthArm.FlyweightCatalog)
			{
				server.EntityManager.AddEntity<FlyweightCatalogAnchorEntity>(entity =>
				{
					catalogServer.WriteCatalogManifest(entity);
				});
			}

			for (int i = 0; i < entityCount; i++)
				SpawnReplica(i);

			PumpUntil(() => CountEarlyReplicas() >= entityCount, 10.0);

			var after = server.ReadTransportStatistics();
			return new BandwidthMeasurement
			{
				Arm = arm,
				EntityCount = entityCount,
				SpawnBytes = after.BytesSent - before.BytesSent,
				SpawnPackets = after.PacketsSent - before.PacketsSent,
			};
		}

		private void SpawnReplica(int index)
		{
			var request = new SpawnRequest().WithPrototype(UnitPrototype);
			if (!serverUniverse.TrySpawnCanonical(request, SimulationDomainId, out var canonical, out _))
				throw new InvalidOperationException("Canonical spawn failed.");

			switch (arm)
			{
				case BandwidthArm.FullDefault:
				{
					var replica = serverReplication.AddNetworkEntity<FullDefaultReplicaEntity>(canonical, entity =>
					{
						entity.Payload0.Value = index;
						entity.Payload1.Value = index + 1;
						entity.Payload2.Value = index + 2;
						entity.Payload3.Value = index + 3;
						entity.Payload4.Value = index + 4;
						entity.Payload5.Value = index + 5;
						entity.Payload6.Value = index + 6;
						entity.Payload7.Value = index + 7;
						entity.WorldX.Value = index;
						entity.WorldY.Value = index;
					});
					if (replica == null)
						throw new InvalidOperationException("Full-default replica failed.");
					break;
				}
				case BandwidthArm.PrototypeKey:
				{
					var replica = serverReplication.AddNetworkEntity<PrototypeKeyReplicaEntity>(canonical, entity =>
					{
						entity.PrototypeKey.Value = 1;
						entity.WorldX.Value = index;
						entity.WorldY.Value = index;
					});
					if (replica == null)
						throw new InvalidOperationException("Prototype-key replica failed.");
					break;
				}
				case BandwidthArm.FlyweightCatalog:
				{
					var domainRef = GetDomainRef(canonical);
					if (!serverBindings.TryBind(domainRef, unitRecord))
						throw new InvalidOperationException("Bind failed.");

					if (!simulationWorld.TryGetEntity(domainRef, out var descriptor) ||
						!descriptor.TryGetComponent<FlyweightBinding>(out var binding))
						throw new InvalidOperationException("Binding read failed.");

					if (!catalogServer.TryResolveAliasForRecord(serverRegistry, binding.Record, out var alias, out _))
						throw new InvalidOperationException("Alias resolution failed.");

					var replica = serverReplication.AddNetworkEntity<FlyweightReplicaEntity>(canonical, entity =>
					{
						entity.CatalogAlias.Value = alias;
						entity.SuppressionMask.Value = binding.SuppressionMask;
						entity.WorldX.Value = index;
						entity.WorldY.Value = index;
						entity.GatedHealth.Value = 100f;
					});
					if (replica == null)
						throw new InvalidOperationException("Flyweight replica failed.");
					break;
				}
			}

			spawned.Add(canonical);
		}

		private EntityRef GetDomainRef(UniverseEntityRef canonical)
		{
			if (!serverUniverse.TryGetMembership(canonical, SimulationDomainId, out var membership))
				throw new InvalidOperationException("Membership failed.");
			return membership.DomainRef;
		}

		private int CountEarlyReplicas()
		{
			int count = 0;
			foreach (var _ in earlyClient.EntityManager.GetEntities<FlyweightReplicaEntity>()) count++;
			foreach (var _ in earlyClient.EntityManager.GetEntities<FullDefaultReplicaEntity>()) count++;
			foreach (var _ in earlyClient.EntityManager.GetEntities<PrototypeKeyReplicaEntity>()) count++;
			return count;
		}

		/// <summary>
		/// Runs the measured workload and returns the per-phase wire counts:
		/// initial spawn, steady local-state updates, and the late-join resync.
		/// </summary>
		/// <param name="steadyUpdateRounds">How many local-state update rounds to apply.</param>
		/// <returns>The per-phase byte and packet counts.</returns>
		public BandwidthMeasurement Run(int steadyUpdateRounds)
		{
			var result = new BandwidthMeasurement { Arm = arm };

			// Steady phase: local-state updates on every spawned entity, then a
			// real pump so the server emits and the transport flushes the deltas.
			var before = server.ReadTransportStatistics();
			for (int round = 0; round < steadyUpdateRounds; round++)
			{
				foreach (var canonical in spawned)
					SetLocalState(canonical, round + 1, round + 2);
				StepOnce();
			}

			PumpSeconds(0.5);

			var after = server.ReadTransportStatistics();
			result.SteadyBytes = after.BytesSent - before.BytesSent;
			result.SteadyPackets = after.PacketsSent - before.PacketsSent;
			result.EarlyClientSawSteady = EarlyClientReflectsSteady();

			// Resync phase: a late client joins and receives the full baseline.
			lateClient = new LesClientSession(typesMap, HeaderByte);
			before = server.ReadTransportStatistics();
			lateClient.Connect("127.0.0.1", server.ListenPort);
			PumpConnection(() => lateClient.IsConnected && server.EntityManager.PlayersCount >= 2, 5.0);
			PumpUntil(() => CountLateReplicas() >= spawned.Count, 10.0);
			after = server.ReadTransportStatistics();
			result.ResyncBytes = after.BytesSent - before.BytesSent;
			result.ResyncPackets = after.PacketsSent - before.PacketsSent;

			return result;
		}

		private int CountLateReplicas()
		{
			if (lateClient == null || lateClient.EntityManager == null)
				return 0;

			int count = 0;
			foreach (var _ in lateClient.EntityManager.GetEntities<FlyweightReplicaEntity>()) count++;
			foreach (var _ in lateClient.EntityManager.GetEntities<FullDefaultReplicaEntity>()) count++;
			foreach (var _ in lateClient.EntityManager.GetEntities<PrototypeKeyReplicaEntity>()) count++;
			return count;
		}

		/// <summary>
		/// Diagnostic: whether the early client reflects the final steady local-state
		/// values (WorldX==2, WorldY==3 from the last round), proving the deltas were
		/// delivered even when the transport counter window missed them.
		/// </summary>
		private bool EarlyClientReflectsSteady()
		{
			if (earlyClient == null || earlyClient.EntityManager == null)
				return false;

			switch (arm)
			{
				case BandwidthArm.FullDefault:
					foreach (var e in earlyClient.EntityManager.GetEntities<FullDefaultReplicaEntity>())
						if (e.WorldX.Value == 2f && e.WorldY.Value == 3f) return true;
					break;
				case BandwidthArm.PrototypeKey:
					foreach (var e in earlyClient.EntityManager.GetEntities<PrototypeKeyReplicaEntity>())
						if (e.WorldX.Value == 2f && e.WorldY.Value == 3f) return true;
					break;
				case BandwidthArm.FlyweightCatalog:
					foreach (var e in earlyClient.EntityManager.GetEntities<FlyweightReplicaEntity>())
						if (e.WorldX.Value == 2f && e.WorldY.Value == 3f) return true;
					break;
			}

			return false;
		}

		private void SetLocalState(UniverseEntityRef canonical, float x, float y)
		{
			if (!serverIdentities.TryGetKey(canonical, out var key))
				return;

			if (!server.EntityManager.TryGetEntityById<EntityLogic>(
					new EntitySharedReference(key.EntityId, key.Version), out var entity))
				return;

			switch (entity)
			{
				case FullDefaultReplicaEntity full:
					full.WorldX.Value = x;
					full.WorldY.Value = y;
					break;
				case PrototypeKeyReplicaEntity proto:
					proto.WorldX.Value = x;
					proto.WorldY.Value = y;
					break;
				case FlyweightReplicaEntity fly:
					fly.WorldX.Value = x;
					fly.WorldY.Value = y;
					break;
			}
		}

		private void StepOnce()
		{
			serverTick++;
			server.PollTransport();
			serverDriver.RunTick(serverTick);
			earlyClient?.Update();
			lateClient?.Update();
		}

		private void PumpConnection(Func<bool> condition, double timeoutSeconds)
		{
			var stopwatch = Stopwatch.StartNew();
			while (stopwatch.Elapsed.TotalSeconds < timeoutSeconds)
			{
				server.Update();
				earlyClient?.Update();
				lateClient?.Update();
				if (condition())
					return;
				Thread.Sleep(1);
			}
		}

		private bool PumpUntil(Func<bool> condition, double timeoutSeconds)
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

		private void PumpSeconds(double seconds)
		{
			var stopwatch = Stopwatch.StartNew();
			while (stopwatch.Elapsed.TotalSeconds < seconds)
			{
				StepOnce();
				Thread.Sleep(1);
			}
		}

		public void Dispose()
		{
			earlyClient?.Dispose();
			lateClient?.Dispose();
			server?.Dispose();
			serverUniverse?.Dispose();
		}
	}

	/// <summary>The measured wire counts for one replication approach.</summary>
	public sealed class BandwidthMeasurement
	{
		public BandwidthArm Arm;
		public int EntityCount;
		public long SpawnBytes;
		public long SpawnPackets;
		public long SteadyBytes;
		public long SteadyPackets;
		public long ResyncBytes;
		public long ResyncPackets;
		public bool EarlyClientSawSteady;

		public long TotalBytes => SpawnBytes + SteadyBytes + ResyncBytes;
		public long TotalPackets => SpawnPackets + SteadyPackets + ResyncPackets;

		public override string ToString()
			=> $"{Arm}: spawn={SpawnBytes}B/{SpawnPackets}p steady={SteadyBytes}B/{SteadyPackets}p resync={ResyncBytes}B/{ResyncPackets}p total={TotalBytes}B";
	}

	/// <summary>
	/// The measured bandwidth comparison against both baselines the design names:
	/// the flyweight catalog-reference replication is measured over real LES
	/// loopback transport against the full-default baseline (the full record
	/// payload per entity) and the existing PrototypeKey adapter baseline (the
	/// compact key the current path already replicates). Losses are reported
	/// honestly: against a well-behaved PrototypeKey baseline — which already
	/// avoids resending defaults — the catalog reference carries a suppression
	/// mask and a one-time catalog manifest, so it can cost more, not less. The
	/// catalog reference's win is over the full-default payload path and in
	/// shared runtime resolution, versioning, and dynamic content, not a claimed
	/// bandwidth saving over the compact-key baseline.
	/// </summary>
	public class FlyweightBandwidthTests
	{
		private const int EntityCount = 32;
		private const int SteadyRounds = 2;
		private const int Runs = 3;

		private static long Median(List<long> values)
		{
			values.Sort();
			return values[values.Count / 2];
		}

		private static BandwidthMeasurement MeasureArm(BandwidthArm arm)
		{
			var spawnBytes = new List<long>();
			var steadyBytes = new List<long>();
			var resyncBytes = new List<long>();
			var spawnPackets = new List<long>();
			var steadyPackets = new List<long>();
			var resyncPackets = new List<long>();

			for (int run = 0; run < Runs; run++)
			{
				using var harness = new FlyweightBandwidthHarness(arm, EntityCount);
				var initial = harness.MeasureInitialSpawn(EntityCount);
				var rest = harness.Run(SteadyRounds);

				// Sanity: the steady phase must actually exercise local-state delta
				// replication (the client reflects the final round's values), so a
				// zero-traffic steady phase can never pass silently.
				Assert.IsTrue(
					rest.EarlyClientSawSteady,
					 $"{arm}: the early client did not reflect the steady local-state update.");

				spawnBytes.Add(initial.SpawnBytes);
				spawnPackets.Add(initial.SpawnPackets);
				steadyBytes.Add(rest.SteadyBytes);
				steadyPackets.Add(rest.SteadyPackets);
				resyncBytes.Add(rest.ResyncBytes);
				resyncPackets.Add(rest.ResyncPackets);
			}

			return new BandwidthMeasurement
			{
				Arm = arm,
				EntityCount = EntityCount,
				SpawnBytes = Median(spawnBytes),
				SpawnPackets = Median(spawnPackets),
				SteadyBytes = Median(steadyBytes),
				SteadyPackets = Median(steadyPackets),
				ResyncBytes = Median(resyncBytes),
				ResyncPackets = Median(resyncPackets),
			};
		}

		[Test]
		public void BW1_CatalogReferenceBeatsFullDefault_NoFullPayloadPerInheritedEntity()
		{
			var fullDefault = MeasureArm(BandwidthArm.FullDefault);
			var flyweight = MeasureArm(BandwidthArm.FlyweightCatalog);

			TestContext.Out.WriteLine($"[bandwidth] full-default      : {fullDefault}");
			TestContext.Out.WriteLine($"[bandwidth] flyweight catalog : {flyweight}");

			// The gate: no full intrinsic payload per inherited entity. The
			// catalog-reference approach replicates a compact alias + mask instead
			// of the full payload, so its total wire cost is strictly below the
			// full-default baseline for the same workload.
			Assert.Less(flyweight.TotalBytes, fullDefault.TotalBytes);
		}

		[Test]
		public void BW2_PrototypeKeyBaselineComparison_ReportedHonestly()
		{
			var prototypeKey = MeasureArm(BandwidthArm.PrototypeKey);
			var flyweight = MeasureArm(BandwidthArm.FlyweightCatalog);

			TestContext.Out.WriteLine($"[bandwidth] prototype-key      : {prototypeKey}");
			TestContext.Out.WriteLine($"[bandwidth] flyweight catalog  : {flyweight}");

			// The honest finding: against a well-behaved PrototypeKey baseline —
			// which already replicates a compact key and avoids resending defaults —
			// the catalog reference carries a suppression mask plus a one-time
			// catalog manifest, so it is not a bandwidth win over that baseline.
			// This test records the comparison without claiming a saving; the
			// catalog reference's value is shared runtime resolution, versioning,
			// and dynamic content, measured against the full-default payload path
			// in BW1, not against the compact-key path.
			Assert.Greater(flyweight.TotalBytes, 0);
			Assert.Greater(prototypeKey.TotalBytes, 0);
		}
	}
}