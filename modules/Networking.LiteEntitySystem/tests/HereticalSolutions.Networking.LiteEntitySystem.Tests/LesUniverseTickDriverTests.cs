using System;
using System.Collections.Generic;
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Multiworld;
using LiteEntitySystem;
using LiteEntitySystem.Transport;
using NUnit.Framework;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// Tick-driver composition tests: the fixed phase order around the replication
	/// manager update and the universe's scheduled tick, and argument guards.
	/// </summary>
	[TestFixture]
	public class LesUniverseTickDriverTests
	{
		[Test]
		public void ConstructorGuards()
		{
			var universe = new EntityUniverse(universeId: 1);
			try
			{
				var manager = new ServerEntityManager(
					ProbeTypes.Build(), LesIntegrationFixture.HeaderByte, 60, ServerSendRate.EqualToFPS);

				Assert.Throws<ArgumentNullException>(() => new LesUniverseTickDriver(null, universe));
				Assert.Throws<ArgumentNullException>(() => new LesUniverseTickDriver(manager, null));

				var driver = new LesUniverseTickDriver(manager, universe);
				Assert.That(driver.EntityManager, Is.SameAs(manager));
				Assert.That(driver.Universe, Is.SameAs(universe));
			}
			finally
			{
				universe.Dispose();
			}
		}

		[Test]
		public void RunTickFiresPhasesInFixedOrder()
		{
			var universe = new EntityUniverse(universeId: 1);
			try
			{
				var manager = new ServerEntityManager(
					ProbeTypes.Build(), LesIntegrationFixture.HeaderByte, 60, ServerSendRate.EqualToFPS);
				var driver = new LesUniverseTickDriver(manager, universe);

				var observed = new List<LesTickPhase>();
				var observedTicks = new List<uint>();
				driver.PhaseExecuted += (phase, tick) =>
				{
					observed.Add(phase);
					observedTicks.Add(tick);
				};

				Assert.That(driver.RunTick(7), Is.True);

				Assert.That(observed, Is.EqualTo(new[]
				{
					LesTickPhase.AfterManagerUpdate,
					LesTickPhase.BeforeUniversePhase,
					LesTickPhase.AfterUniversePhase,
				}));
				Assert.That(observedTicks, Is.All.EqualTo(7u));
			}
			finally
			{
				universe.Dispose();
			}
		}

		[Test]
		public void RunTickReturnsUniverseScheduledTickResult()
		{
			var universe = new EntityUniverse(universeId: 1);
			try
			{
				var manager = new ServerEntityManager(
					ProbeTypes.Build(), LesIntegrationFixture.HeaderByte, 60, ServerSendRate.EqualToFPS);
				var driver = new LesUniverseTickDriver(manager, universe);

				Assert.That(driver.RunTick(1), Is.True);
				Assert.That(driver.RunTick(2), Is.True);
			}
			finally
			{
				universe.Dispose();
			}
		}
	}

	/// <summary>
	/// Client-side argument guards over a real client manager hosted on the
	/// deterministic in-memory peer (no transport needed for construction).
	/// </summary>
	[TestFixture]
	public class LesClientSideGuardsTests
	{
		private EntityUniverse universe;
		private ClientEntityManager clientManager;

		[SetUp]
		public void SetUp()
		{
			universe = new EntityUniverse(universeId: 2);
			clientManager = new ClientEntityManager(
				ProbeTypes.Build(), new DirectConnection().ClientPeer, LesIntegrationFixture.HeaderByte);
		}

		[TearDown]
		public void TearDown() => universe?.Dispose();

		[Test]
		public void ProjectionAdapterConstructorGuards()
		{
			var identities = new LesNetworkIdentityMap(sessionEpoch: 1);

			Assert.Throws<ArgumentNullException>(
				() => new LesClientProjectionAdapter(null, universe, 1, identities));
			Assert.Throws<ArgumentNullException>(
				() => new LesClientProjectionAdapter(clientManager, null, 1, identities));
			Assert.Throws<ArgumentNullException>(
				() => new LesClientProjectionAdapter(clientManager, universe, 1, null));
			Assert.Throws<ArgumentOutOfRangeException>(
				() => new LesClientProjectionAdapter(clientManager, universe, 0, identities));
		}

		[Test]
		public void RegisterPrototypeRejectsInvalidPrototype()
		{
			var adapter = new LesClientProjectionAdapter(
				clientManager, universe, 1, new LesNetworkIdentityMap(1));

			Assert.Throws<ArgumentNullException>(
				() => adapter.RegisterPrototype(1, PrototypeRef.None));
		}

		[Test]
		public void SubscribeToProjectionsRejectsNullSelector()
		{
			var adapter = new LesClientProjectionAdapter(
				clientManager, universe, 1, new LesNetworkIdentityMap(1));

			Assert.Throws<ArgumentNullException>(
				() => adapter.SubscribeToProjections<ReplicatedProbe>(null));
		}

		[Test]
		public void ServerSessionConstructorGuards()
		{
			Assert.Throws<ArgumentNullException>(
				() => new LesServerSession(null, 1, 60, ServerSendRate.EqualToFPS));
			Assert.Throws<ArgumentOutOfRangeException>(
				() => new LesServerSession(ProbeTypes.Build(), 1, 0, ServerSendRate.EqualToFPS));
		}

		[Test]
		public void ClientSessionConstructorGuards()
		{
			Assert.Throws<ArgumentNullException>(() => new LesClientSession(null, 1));
		}

		[Test]
		public void ClientSessionConnectRejectsDoubleStart()
		{
			var session = new LesClientSession(ProbeTypes.Build(), 1);
			try
			{
				// Connect against an unroutable loopback port: the attempt starts, the
				// second start is rejected by the guard.
				session.Connect("127.0.0.1", 1);
				Assert.Throws<InvalidOperationException>(() => session.Connect("127.0.0.1", 1));
			}
			finally
			{
				session.Dispose();
			}
		}
	}
}