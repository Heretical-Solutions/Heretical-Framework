using System;
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;
using NUnit.Framework;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// Server publication adapter contract tests over a bare server manager and a
	/// real universe: binding validation, lifecycle primitives, change-record
	/// routing, and argument guards.
	/// </summary>
	[TestFixture]
	public class LesServerReplicationAdapterTests
	{
		private ServerEntityManager entityManager;
		private EntityUniverse universe;
		private ArchECSEntityManager world;
		private LesNetworkIdentityMap identities;
		private LesServerReplicationAdapter adapter;

		[SetUp]
		public void SetUp()
		{
			entityManager = new ServerEntityManager(
				ProbeTypes.Build(), LesIntegrationFixture.HeaderByte, 60, ServerSendRate.EqualToFPS);
			universe = new EntityUniverse(universeId: 1);
			world = new ArchECSEntityManager(defaultPolicies: ProbeDefaultPolicies.Create());
			Assert.That(universe.TryRegisterDomain(LesIntegrationFixture.SimulationDomainId, world));
			world.Prototypes.TryAddPrototype(
				new PrototypeRef("probe"),
				new object[] { new ProbeStateComponent() });

			identities = new LesNetworkIdentityMap(sessionEpoch: 1);
			adapter = new LesServerReplicationAdapter(
				entityManager, universe, LesIntegrationFixture.SimulationDomainId, identities);
		}

		[TearDown]
		public void TearDown()
		{
			universe?.Dispose();
		}

		private UniverseEntityRef SpawnProbeCanonical()
		{
			Assert.That(universe.TrySpawnCanonical(
				new SpawnRequest().WithPrototype("probe"),
				LesIntegrationFixture.SimulationDomainId,
				out var canonical,
				out _));
			return canonical;
		}

		[Test]
		public void ConstructorGuards()
		{
			Assert.Throws<ArgumentNullException>(
				() => new LesServerReplicationAdapter(null, universe, 1, identities));
			Assert.Throws<ArgumentNullException>(
				() => new LesServerReplicationAdapter(entityManager, null, 1, identities));
			Assert.Throws<ArgumentNullException>(
				() => new LesServerReplicationAdapter(entityManager, universe, 1, null));
			Assert.Throws<ArgumentOutOfRangeException>(
				() => new LesServerReplicationAdapter(entityManager, universe, 0, identities));
		}

		[Test]
		public void AddNetworkEntityBindsAndResolves()
		{
			var canonical = SpawnProbeCanonical();

			var probe = adapter.AddNetworkEntity<ReplicatedProbe>(canonical);

			Assert.That(probe, Is.Not.Null);
			Assert.That(probe.IsDestroyed, Is.False);
			Assert.That(identities.Count, Is.EqualTo(1));
			Assert.That(adapter.TryGetNetworkEntity(
				new LesNetworkEntityKey(probe.Id, probe.Version), out var resolved), Is.True);
			Assert.That(resolved, Is.SameAs(probe));
			Assert.That(adapter.TryResolveCanonical(
				new LesNetworkEntityKey(probe.Id, probe.Version), out var bound), Is.True);
			Assert.That(bound, Is.EqualTo(canonical));
		}

		[Test]
		public void AddNetworkEntityFailsForUnboundCanonical()
		{
			var dead = new UniverseEntityRef(999, 0, 1);

			var probe = adapter.AddNetworkEntity<ReplicatedProbe>(dead);

			Assert.That(probe, Is.Null);
			Assert.That(identities.Count, Is.EqualTo(0));
		}

		[Test]
		public void RemoveNetworkEntityTombstonesAndDestroys()
		{
			var canonical = SpawnProbeCanonical();
			var probe = adapter.AddNetworkEntity<ReplicatedProbe>(canonical);
			Assert.That(probe, Is.Not.Null);

			Assert.That(adapter.RemoveNetworkEntity(canonical), Is.True);
			Assert.That(probe.IsDestroyed, Is.True);
			Assert.That(identities.Count, Is.EqualTo(0));
			Assert.That(adapter.RemoveNetworkEntity(canonical), Is.False);
		}

		[Test]
		public void TryBindRejectsForeignOrDestroyedEntities()
		{
			var canonical = SpawnProbeCanonical();

			Assert.That(adapter.TryBind(canonical, null), Is.False);

			var probe = adapter.AddNetworkEntity<ReplicatedProbe>(canonical);
			probe.Destroy();
			Assert.That(adapter.TryBind(canonical, probe), Is.False);
		}

		[Test]
		public void PublishChangesRoutesToRegisteredHandler()
		{
			var canonical = SpawnProbeCanonical();
			var probe = adapter.AddNetworkEntity<ReplicatedProbe>(canonical);
			Assert.That(probe, Is.Not.Null);

			var domainRef = GetDomainRef(canonical);
			Assert.That(world.TryGetEntity(domainRef, out var descriptor));
			Assert.That(descriptor.TryGetComponent(out ProbeStateComponent state));

			state.Score = 42;
			var tracker = new EntityChangeTracker(world, EEntityChangeTrackingPolicy.ExplicitRecording);
			tracker.RecordComponentChanged<ProbeStateComponent>(domainRef);

			EntityChangeRecord received = default;
			UniverseEntityRef receivedCanonical = default;
			adapter.RegisterChangeHandler<ProbeStateComponent>(
				(record, boundCanonical, entity) =>
				{
					received = record;
					receivedCanonical = boundCanonical;
				});

			adapter.PublishChanges(tracker);

			Assert.That(received.Kind, Is.EqualTo(EEntityChangeKind.ComponentChanged));
			Assert.That(receivedCanonical, Is.EqualTo(canonical));
			Assert.That(tracker.PendingChangeCount, Is.EqualTo(0));
		}

		[Test]
		public void PublishChangesSkipsUnboundEntitiesAndUnregisteredTypes()
		{
			var canonical = SpawnProbeCanonical();
			var domainRef = GetDomainRef(canonical);

			var tracker = new EntityChangeTracker(world, EEntityChangeTrackingPolicy.ExplicitRecording);
			tracker.RecordComponentChanged<ProbeStateComponent>(domainRef);
			tracker.RecordComponentChanged<PawnStateComponent>(domainRef);

			// No handlers registered, no bindings: everything is consumed without dispatch.
			adapter.PublishChanges(tracker);

			Assert.That(tracker.PendingChangeCount, Is.EqualTo(0));
		}

		[Test]
		public void PublishChangesNullTrackerThrows()
		{
			Assert.Throws<ArgumentNullException>(() => adapter.PublishChanges(null));
		}

		[Test]
		public void ToggleSyncGroupNullPlayerThrows()
		{
			Assert.Throws<ArgumentNullException>(
				() => adapter.ToggleSyncGroup(null, UniverseEntityRef.None, SyncGroup.SyncGroup1, true));
		}

		private EntityRef GetDomainRef(UniverseEntityRef canonical)
		{
			Assert.That(universe.TryGetMembership(
				canonical, LesIntegrationFixture.SimulationDomainId, out var membership));
			return membership.DomainRef;
		}
	}
}