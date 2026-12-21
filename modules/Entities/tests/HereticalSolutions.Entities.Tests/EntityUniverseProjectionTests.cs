using System;

using NUnit.Framework;

using Arch.Core;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Component carrying a canonical reference for the cross-domain reference
	/// proof: canonical identity is universe-wide, so the same reference is
	/// valid in every domain the target resolves in.
	/// </summary>
	public struct UniverseCanonicalTarget
	{
		public UniverseEntityRef Target;
	}

	/// <summary>
	/// Projection composition proofs for the entity universe: a bridge
	/// projection registered as a universe-managed projection (add/update/remove
	/// and marker behavior through the registered path, lifecycle despawn
	/// cleanup), projection-definition registration with the one-way ownership
	/// policy, the canonical-projection resolver, and the documented
	/// cross-domain target-despawn policy (keep-stale-and-reject).
	/// </summary>
	public class EntityUniverseProjectionTests
	{
		private const int SimulationDomain = 1;

		private const int PresentationDomain = 2;

		private const int ProofUniverseId = 1;

		private static IEntityWithComponents ComponentsOf(IEntityDescriptor descriptor)
		{
			return (IEntityWithComponents)descriptor;
		}

		// ------------------------------------------------------------------
		// Registered bridge projections.
		// ------------------------------------------------------------------

		[Test]
		public void RegisteredBridgeProjection_AddUpdateRemoveThroughTheRegisteredPath()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			var bridge = new WorldBridge(
				simulation, presentation, new[] { typeof(UniverseRenderTransform) });
			Assert.IsTrue(universe.TryRegisterProjection(bridge, SimulationDomain));

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor);
			ComponentsOf(simDescriptor).TryAddComponent(
				new UniverseRenderTransform { X = 1f, Y = 2f, Z = 3f });

			// Add.
			bridge.Sync();
			Assert.IsTrue(universe.TryResolveProjection(entity, out var projection));
			Assert.AreEqual(presentation.WorldId, projection.WorldId);
			Assert.IsTrue(presentation.HasEntity(projection));
			presentation.TryGetEntity(projection, out var projectionDescriptor);
			Assert.IsTrue(ComponentsOf(projectionDescriptor).TryGetComponent<UniverseRenderTransform>(
				out var transform));
			Assert.AreEqual(2f, transform.Y);

			// Update.
			ComponentsOf(simDescriptor).TryReplaceComponent(
				new UniverseRenderTransform { X = 9f, Y = 8f, Z = 7f });
			bridge.Sync();
			presentation.TryGetEntity(projection, out projectionDescriptor);
			Assert.IsTrue(ComponentsOf(projectionDescriptor).TryGetComponent<UniverseRenderTransform>(
				out transform));
			Assert.AreEqual(8f, transform.Y);

			// Remove: the mirrored component leaves the projection within the
			// same pass while the authority lives; the projection entity and
			// the resolver mapping remain.
			ComponentsOf(simDescriptor).TryRemoveComponent<UniverseRenderTransform>();
			bridge.Sync();
			presentation.TryGetEntity(projection, out projectionDescriptor);
			Assert.IsFalse(ComponentsOf(projectionDescriptor).HasComponent<UniverseRenderTransform>());
			Assert.IsTrue(presentation.HasEntity(projection));
			Assert.IsTrue(universe.TryResolveProjection(entity, out var stillResolved));
			Assert.AreEqual(projection, stillResolved);
		}

		[Test]
		public void RegisteredBridgeProjection_MarkerLoss_DespnawnsProjection()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			var bridge = new WorldBridge(
				simulation, presentation,
				new[] { typeof(UniverseRenderTransform) },
				markerComponentType: typeof(UniverseChurnA));
			universe.TryRegisterProjection(bridge, SimulationDomain);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor);
			ComponentsOf(simDescriptor).TryAddComponent(new UniverseChurnA { A = 1 });
			ComponentsOf(simDescriptor).TryAddComponent(
				new UniverseRenderTransform { X = 1f, Y = 1f, Z = 1f });

			bridge.Sync();
			Assert.IsTrue(universe.TryResolveProjection(entity, out var projection));

			// Marker lost: the bridge destroys-projection policy despawns and
			// unmaps; the resolver reports no projection.
			ComponentsOf(simDescriptor).TryRemoveComponent<UniverseChurnA>();
			bridge.Sync();
			Assert.IsFalse(universe.TryResolveProjection(entity, out _));
			Assert.IsFalse(presentation.HasEntity(projection));
			Assert.AreEqual(0, bridge.Projections.Count);

			// Marker restored: a fresh projection appears on a later pass.
			ComponentsOf(simDescriptor).TryAddComponent(new UniverseChurnA { A = 2 });
			bridge.Sync();
			Assert.IsTrue(universe.TryResolveProjection(entity, out var reprojected));
			Assert.IsTrue(presentation.HasEntity(reprojected));
		}

		[Test]
		public void UniverseDespawn_RemovesBridgeProjectionThroughTheRegisteredPath()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			var bridge = new WorldBridge(
				simulation, presentation, new[] { typeof(UniverseRenderTransform) });
			universe.TryRegisterProjection(bridge, SimulationDomain);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor);
			ComponentsOf(simDescriptor).TryAddComponent(
				new UniverseRenderTransform { X = 1f, Y = 2f, Z = 3f });
			bridge.Sync();

			universe.TryGetMembership(entity, SimulationDomain, out var membership);
			var authorityRef = membership.DomainRef;
			Assert.IsTrue(bridge.TryGetProjection(authorityRef, out var projection));
			Assert.IsTrue(presentation.HasEntity(projection));

			// The universe lifecycle despawns the authority; the registered
			// projection path removes the projection immediately — before any
			// further Sync.
			Assert.IsTrue(universe.TryDespawnCanonical(entity));
			Assert.IsFalse(presentation.HasEntity(projection));
			Assert.IsFalse(bridge.TryGetProjection(authorityRef, out _));
			Assert.AreEqual(0, bridge.Projections.Count);
			Assert.IsFalse(simulation.HasEntity(authorityRef));
			Assert.IsFalse(universe.TryResolveProjection(entity, out _));

			// The next Sync pass has nothing left to clean for that authority.
			bridge.Sync();
			Assert.AreEqual(0, bridge.Projections.Count);
		}

		[Test]
		public void TryRegisterProjection_ValidatesTheDocumentedComposition()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			var bridge = new WorldBridge(
				simulation, presentation, new[] { typeof(UniverseRenderTransform) });

			Assert.Throws<ArgumentNullException>(
				() => universe.TryRegisterProjection(null, SimulationDomain));
			Assert.Throws<InvalidOperationException>(
				() => universe.TryRegisterProjection(bridge, 999));

			// The bridge's source manager must be the domain's manager.
			var foreignBridge = new WorldBridge(
				presentation, simulation, new[] { typeof(UniverseRenderTransform) });
			Assert.IsFalse(universe.TryRegisterProjection(foreignBridge, SimulationDomain));

			// Registration is idempotent for the same pair; the same bridge
			// under a different domain fails.
			Assert.IsTrue(universe.TryRegisterProjection(bridge, SimulationDomain));
			Assert.IsTrue(universe.TryRegisterProjection(bridge, SimulationDomain));
			Assert.IsFalse(universe.TryRegisterProjection(bridge, PresentationDomain));

			// A second, distinct bridge for the same source domain registers.
			var secondBridge = new WorldBridge(
				simulation, presentation, new[] { typeof(UniverseRenderMesh) });
			Assert.IsTrue(universe.TryRegisterProjection(secondBridge, SimulationDomain));
		}

		[Test]
		public void TryResolveProjection_ResolvesLiveProjectionAndValidatesLiveness()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			var bridge = new WorldBridge(
				simulation, presentation, new[] { typeof(UniverseRenderTransform) });
			universe.TryRegisterProjection(bridge, SimulationDomain);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor);
			ComponentsOf(simDescriptor).TryAddComponent(
				new UniverseRenderTransform { X = 1f, Y = 1f, Z = 1f });
			bridge.Sync();

			Assert.IsTrue(universe.TryResolveProjection(entity, out var projection));
			Assert.IsTrue(presentation.HasEntity(projection));

			// An entity without a membership in the projection's source domain
			// never resolves.
			universe.TrySpawnCanonical(new SpawnRequest(), PresentationDomain, out var other, out _);
			Assert.IsFalse(universe.TryResolveProjection(other, out _));

			// A dead projection is never reported, even while still mapped.
			presentation.TryDespawn(projection);
			Assert.IsFalse(universe.TryResolveProjection(entity, out _));

			// A retired canonical reference never resolves.
			Assert.IsTrue(universe.TryDespawnCanonical(entity));
			Assert.IsFalse(universe.TryResolveProjection(entity, out _));
		}

		// ------------------------------------------------------------------
		// Projection definitions and the one-way ownership policy.
		// ------------------------------------------------------------------

		[Test]
		public void TryRegisterProjectedComponent_EnforcesOwnershipAndOneWayPolicy()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var audio = new ArchECSEntityManager(worldId: 2);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);
			universe.TryRegisterDomain(3, audio);

			// Ownership must be registered before the projection, and the
			// source domain must be the owner.
			Assert.IsFalse(universe.TryRegisterProjectedComponent(
				typeof(UniverseChurnA), SimulationDomain, PresentationDomain));

			Assert.IsTrue(universe.TryRegisterComponentOwnership(
				typeof(UniverseSimHealth), SimulationDomain));
			Assert.IsTrue(universe.TryRegisterProjectedComponent(
				typeof(UniverseSimHealth), SimulationDomain, PresentationDomain));
			Assert.IsTrue(universe.TryRegisterProjectedComponent(
				typeof(UniverseSimHealth), SimulationDomain, PresentationDomain));

			// Same domain and conflicting targets fail.
			Assert.IsFalse(universe.TryRegisterProjectedComponent(
				typeof(UniverseSimHealth), SimulationDomain, SimulationDomain));
			Assert.IsFalse(universe.TryRegisterProjectedComponent(
				typeof(UniverseSimHealth), SimulationDomain, 3));

			// The target domain can never become the authoritative owner of a
			// projected type; the owner domain stays idempotent.
			Assert.IsFalse(universe.TryRegisterComponentOwnership(
				typeof(UniverseSimHealth), PresentationDomain));
			Assert.IsTrue(universe.TryRegisterComponentOwnership(
				typeof(UniverseSimHealth), SimulationDomain));

			// A type owned by another domain is not projectable from here.
			Assert.IsTrue(universe.TryRegisterComponentOwnership(
				typeof(UniverseChurnA), PresentationDomain));
			Assert.IsFalse(universe.TryRegisterProjectedComponent(
				typeof(UniverseChurnA), SimulationDomain, PresentationDomain));
		}

		[Test]
		public void ProjectedComponent_AuthoritativeMutationIsEnforcedInOwnerDomainOnly()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			Assert.IsTrue(universe.TryRegisterComponentOwnership(
				typeof(UniverseSimHealth), SimulationDomain));
			Assert.IsTrue(universe.TryRegisterProjectedComponent(
				typeof(UniverseSimHealth), SimulationDomain, PresentationDomain));

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);

			// The owning domain mutates authoritatively; the projection target
			// domain cannot (it can never own the type), so both of its
			// component commands are rejected.
			universe.QueueAddComponent(
				entity, SimulationDomain,
				ComponentOverride.Create(new UniverseSimHealth { Value = 5 }));
			universe.QueueAddComponent(
				entity, PresentationDomain,
				ComponentOverride.Create(new UniverseSimHealth { Value = 9 }));
			universe.QueueRemoveComponent(entity, PresentationDomain, typeof(UniverseSimHealth));

			Assert.AreEqual(1, universe.DrainStructuralCommands());

			universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor);
			Assert.IsTrue(ComponentsOf(simDescriptor).TryGetComponent<UniverseSimHealth>(out var health));
			Assert.AreEqual(5, health.Value);
			universe.TryResolveLive(entity, PresentationDomain, out var presentationDescriptor);
			Assert.IsFalse(ComponentsOf(presentationDescriptor).HasComponent<UniverseSimHealth>());
		}

		// ------------------------------------------------------------------
		// Cross-domain canonical references and the target-despawn policy.
		// ------------------------------------------------------------------

		[Test]
		public void CrossDomainCanonicalReference_TargetDespawnPolicy_KeepsStaleAndRejectsResolution()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			var bridge = new WorldBridge(
				simulation, presentation, new[] { typeof(UniverseCanonicalTarget) });
			universe.TryRegisterProjection(bridge, SimulationDomain);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var source, out _);
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var target, out _);
			universe.TryAttachDomain(target, PresentationDomain);

			universe.TryResolveLive(source, SimulationDomain, out var sourceDescriptor);
			ComponentsOf(sourceDescriptor).TryAddComponent(
				new UniverseCanonicalTarget { Target = target });

			bridge.Sync();

			// The canonical reference crosses the domain boundary unchanged
			// (canonical identity is universe-wide) and resolves to the
			// target's distinct native entity in the presentation domain.
			universe.TryGetMembership(source, SimulationDomain, out var sourceMembership);
			Assert.IsTrue(bridge.TryGetProjection(sourceMembership.DomainRef, out var projection));
			presentation.TryGetEntity(projection, out var projectionDescriptor);
			Assert.IsTrue(ComponentsOf(projectionDescriptor).TryGetComponent<UniverseCanonicalTarget>(
				out var projected));
			Assert.AreEqual(target, projected.Target);
			Assert.IsTrue(universe.TryResolveLive(target, PresentationDomain, out var targetInPresentation));
			universe.TryResolveLive(target, SimulationDomain, out var targetInSimulation);
			Assert.AreNotEqual(
				((ArchECSEntityDescriptor)targetInSimulation).Entity,
				((ArchECSEntityDescriptor)targetInPresentation).Entity);

			// Documented minimal target-despawn policy: keep-stale-and-reject.
			// Despawning the target through the universe lifecycle leaves the
			// source components holding the stale canonical reference, every
			// resolution of the retired target fails honestly, and no source
			// cleanup, component removal, or event happens.
			Assert.IsTrue(universe.TryDespawnCanonical(target));

			presentation.TryGetEntity(projection, out projectionDescriptor);
			Assert.IsTrue(ComponentsOf(projectionDescriptor).TryGetComponent<UniverseCanonicalTarget>(
				out projected));
			Assert.AreEqual(target, projected.Target);
			universe.TryResolveLive(source, SimulationDomain, out sourceDescriptor);
			Assert.IsTrue(ComponentsOf(sourceDescriptor).TryGetComponent<UniverseCanonicalTarget>(
				out projected));
			Assert.AreEqual(target, projected.Target);

			Assert.IsFalse(universe.TryResolveLive(target, SimulationDomain, out _));
			Assert.IsFalse(universe.TryResolveLive(target, PresentationDomain, out _));

			// The source and its projection survive untouched.
			Assert.IsTrue(universe.IsCanonicalAlive(source));
			bridge.Sync();
			Assert.IsTrue(bridge.TryGetProjection(sourceMembership.DomainRef, out _));
		}

		[Test]
		public void OrphanedAuthority_ResolverRejects_AndBridgeSyncCleansUp()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			var bridge = new WorldBridge(
				simulation, presentation, new[] { typeof(UniverseRenderTransform) });
			universe.TryRegisterProjection(bridge, SimulationDomain);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor);
			ComponentsOf(simDescriptor).TryAddComponent(
				new UniverseRenderTransform { X = 1f, Y = 1f, Z = 1f });
			bridge.Sync();
			Assert.IsTrue(universe.TryResolveProjection(entity, out var projection));

			// Native destruction bypasses the universe: the membership record
			// survives (reconciliation semantics) but the authority is no
			// longer natively alive.
			simulation.World.Destroy(((ArchECSEntityDescriptor)simDescriptor).Entity);

			// The resolver never reports an orphaned projection as live.
			Assert.IsTrue(universe.HasMembership(entity, SimulationDomain));
			Assert.IsFalse(universe.IsCanonicalAlive(entity));
			Assert.IsFalse(universe.TryResolveProjection(entity, out _));

			// The bridge's own cleanup pass removes the orphan mapping and
			// despawns the projection.
			bridge.Sync();
			Assert.AreEqual(0, bridge.Projections.Count);
			Assert.IsFalse(presentation.HasEntity(projection));
		}
	}
}