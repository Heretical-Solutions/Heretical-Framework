using System;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Universe.Unity.Tests
{
	/// <summary>
	/// Bootstrap proofs for the Unity host composition root: domain creation
	/// over the concrete Arch manager, honest registration failures, disposal
	/// coherence (the universe and the host-owned domain managers are disposed
	/// together), and the documented consumer-owned-manager ownership policy.
	/// </summary>
	public class UniverseHostTests
	{
		private const int SimulationDomain = 1;

		private const int PresentationDomain = 2;

		private const int ProofUniverseId = 1;

		[Test]
		public void CreateDomain_RegistersLiveDomainAndReturnsManager()
		{
			using var host = new UniverseHost(ProofUniverseId);

			var simulation = host.CreateDomain(SimulationDomain, worldId: 0);
			var presentation = host.CreateDomain(PresentationDomain, worldId: 1);

			Assert.AreEqual(0, simulation.WorldId);
			Assert.AreEqual(1, presentation.WorldId);

			Assert.IsTrue(host.Universe.TrySpawnCanonical(
				new SpawnRequest(), SimulationDomain, out var entity, out _));
			Assert.IsTrue(host.Universe.IsCanonicalAlive(entity));
			Assert.IsTrue(host.Universe.TryResolveLive(
				entity, SimulationDomain, out var descriptor));
			Assert.IsNotNull(descriptor);

			host.Universe.TryGetMembership(entity, SimulationDomain, out var membership);
			Assert.AreEqual(SimulationDomain, membership.DomainId);
			Assert.AreEqual(0, membership.DomainRef.WorldId);
			Assert.IsTrue(membership.DomainRef.IsValid);
		}

		[Test]
		public void CreateDomain_InvalidDomainId_Throws()
		{
			using var host = new UniverseHost(ProofUniverseId);

			Assert.Throws<ArgumentOutOfRangeException>(
				() => host.CreateDomain(0));
			Assert.Throws<ArgumentOutOfRangeException>(
				() => host.CreateDomain(-1));
		}

		[Test]
		public void CreateDomain_DomainAlreadyRegisteredWithDifferentManager_Throws()
		{
			using var host = new UniverseHost(ProofUniverseId);
			host.CreateDomain(SimulationDomain);

			Assert.Throws<InvalidOperationException>(
				() => host.CreateDomain(SimulationDomain));
		}

		[Test]
		public void CreateDomain_AfterDispose_Throws()
		{
			var host = new UniverseHost(ProofUniverseId);
			host.Dispose();

			Assert.Throws<InvalidOperationException>(
				() => host.CreateDomain(SimulationDomain));
		}

		[Test]
		public void Dispose_DisposesOwnedDomainManagersAndUniverse()
		{
			var host = new UniverseHost(ProofUniverseId);
			var simulation = host.CreateDomain(SimulationDomain);

			Assert.IsTrue(host.Universe.TrySpawnCanonical(
				new SpawnRequest(), SimulationDomain, out var entity, out _));
			Assert.AreEqual(1, simulation.AllEntities.Count());

			host.Dispose();

			Assert.IsTrue(host.IsDisposed);
			// The host-owned manager ran its teardown protocol: its registry is
			// cleared.
			Assert.AreEqual(0, simulation.AllEntities.Count());
			// The universe is disposed and reports honest false afterwards.
			Assert.IsFalse(host.Universe.TrySpawnCanonical(
				new SpawnRequest(), SimulationDomain, out _, out _));
			Assert.IsFalse(host.Universe.IsCanonicalAlive(entity));
		}

		[Test]
		public void Dispose_IsIdempotent()
		{
			var host = new UniverseHost(ProofUniverseId);
			host.CreateDomain(SimulationDomain);

			host.Dispose();
			Assert.DoesNotThrow(() => host.Dispose());
		}

		[Test]
		public void Dispose_DoesNotDisposeConsumerOwnedManagers()
		{
			using var host = new UniverseHost(ProofUniverseId);
			using var consumerManager = new ArchECSEntityManager(worldId: 5);

			Assert.IsTrue(host.Universe.TryRegisterDomain(3, consumerManager));
			Assert.IsTrue(host.Universe.TrySpawnCanonical(
				new SpawnRequest().WithWorldId(5), 3, out _, out _));
			Assert.AreEqual(1, consumerManager.AllEntities.Count());

			host.Dispose();

			// The universe's documented policy leaves registered managers to the
			// caller: the consumer-owned manager is NOT disposed by the host —
			// its registry (and the spawned entity) survives.
			Assert.AreEqual(1, consumerManager.AllEntities.Count());
		}
	}
}