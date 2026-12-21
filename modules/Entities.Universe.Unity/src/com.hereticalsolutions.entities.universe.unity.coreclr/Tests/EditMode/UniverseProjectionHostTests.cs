using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Universe.Unity.Tests
{
	/// <summary>
	/// Projection/host-binding proofs over the Unity host bootstrap: a bridge
	/// projection registered through the host resolves and copies the mirrored
	/// component from the authority domain into the projection domain, and a
	/// canonical despawn removes the projection through the registered path.
	/// </summary>
	public class UniverseProjectionHostTests
	{
		private const int SimulationDomain = 1;

		private const int PresentationDomain = 2;

		private const int ProofUniverseId = 1;

		[Test]
		public void HostBootstrap_BridgeProjection_ResolvesAndCopiesValues()
		{
			using var host = new UniverseHost(ProofUniverseId);
			var simulation = host.CreateDomain(SimulationDomain, worldId: 0);
			var presentation = host.CreateDomain(PresentationDomain, worldId: 1);

			Assert.IsTrue(host.Universe.TryRegisterComponentOwnership(
				typeof(HostTestTransform), SimulationDomain));

			var bridge = new WorldBridge(
				simulation, presentation, new[] { typeof(HostTestTransform) });

			Assert.IsTrue(host.Universe.TryRegisterProjection(
				bridge, SimulationDomain));
			Assert.IsTrue(host.Universe.TryRegisterProjectedComponent(
				typeof(HostTestTransform), SimulationDomain, PresentationDomain));

			Assert.IsTrue(host.Universe.TrySpawnCanonical(
				new SpawnRequest(), SimulationDomain, out var entity, out _));
			host.Universe.TryResolveLive(entity, SimulationDomain, out var authority);
			((IEntityWithComponents)authority).TryAddComponent(
				new HostTestTransform { X = 1f, Y = 2f, Z = 3f });

			bridge.Sync();

			Assert.IsTrue(host.Universe.TryResolveProjection(entity, out var projection));
			Assert.AreEqual(presentation.WorldId, projection.WorldId);
			Assert.IsTrue(presentation.HasEntity(projection));
			presentation.TryGetEntity(projection, out var projectionDescriptor);
			Assert.IsTrue(((IEntityWithComponents)projectionDescriptor)
				.TryGetComponent<HostTestTransform>(out var transform));
			Assert.AreEqual(2f, transform.Y);
		}

		[Test]
		public void HostBootstrap_CanonicalDespawn_RemovesProjectionThroughRegisteredPath()
		{
			using var host = new UniverseHost(ProofUniverseId);
			var simulation = host.CreateDomain(SimulationDomain, worldId: 0);
			var presentation = host.CreateDomain(PresentationDomain, worldId: 1);

			Assert.IsTrue(host.Universe.TryRegisterComponentOwnership(
				typeof(HostTestTransform), SimulationDomain));

			var bridge = new WorldBridge(
				simulation, presentation, new[] { typeof(HostTestTransform) });

			Assert.IsTrue(host.Universe.TryRegisterProjection(
				bridge, SimulationDomain));
			Assert.IsTrue(host.Universe.TryRegisterProjectedComponent(
				typeof(HostTestTransform), SimulationDomain, PresentationDomain));

			Assert.IsTrue(host.Universe.TrySpawnCanonical(
				new SpawnRequest(), SimulationDomain, out var entity, out _));
			host.Universe.TryResolveLive(entity, SimulationDomain, out var authority);
			((IEntityWithComponents)authority).TryAddComponent(
				new HostTestTransform { X = 1f, Y = 2f, Z = 3f });
			bridge.Sync();

			Assert.IsTrue(host.Universe.TryResolveProjection(entity, out var projection));

			// The universe lifecycle despawns the authority; the registered
			// projection path removes the projection immediately — before any
			// further Sync.
			Assert.IsTrue(host.Universe.TryDespawnCanonical(entity));
			Assert.IsFalse(presentation.HasEntity(projection));
			Assert.AreEqual(0, bridge.Projections.Count);
			Assert.IsFalse(host.Universe.TryResolveProjection(entity, out _));
			Assert.AreEqual(0, presentation.AllEntities.Count());
		}
	}
}