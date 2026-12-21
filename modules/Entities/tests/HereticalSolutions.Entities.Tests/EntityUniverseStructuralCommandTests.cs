using System;
using System.Linq;

using NUnit.Framework;

using Arch.Core;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Tick-aligned structural command queue proofs for the entity universe:
	/// deferral and single application at the drain boundary, FIFO ordering,
	/// playback validation of full references and membership state, attach
	/// idempotency for the same operation id, ownership enforcement on
	/// component commands, and the fixed-tick catch-up budget.
	/// </summary>
	public class EntityUniverseStructuralCommandTests
	{
		private const int SimulationDomain = 1;

		private const int PresentationDomain = 2;

		private const int ProofUniverseId = 1;

		private static IEntityWithComponents ComponentsOf(IEntityDescriptor descriptor)
		{
			return (IEntityWithComponents)descriptor;
		}

		private static int HealthValueOf(IEntityDescriptor descriptor)
		{
			return ComponentsOf(descriptor).TryGetComponent<UniverseSimHealth>(out var health)
				? health.Value
				: 0;
		}

		// ------------------------------------------------------------------
		// Deferral and single application.
		// ------------------------------------------------------------------

		[Test]
		public void QueuedOperations_AreDeferredAndAppliedOnce()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);
			universe.TryRegisterComponentOwnership(typeof(UniverseSimHealth), SimulationDomain);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			// Queue during iteration: nothing is applied before the drain.
			universe.QueueAddComponent(
				entity, SimulationDomain,
				ComponentOverride.Create(new UniverseSimHealth { Value = 5 }));
			universe.QueueAttachDomain(entity, PresentationDomain, 11);

			Assert.AreEqual(2, universe.PendingStructuralCommands);
			Assert.IsFalse(universe.HasMembership(entity, PresentationDomain));
			Assert.IsTrue(universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor));
			Assert.IsFalse(ComponentsOf(simDescriptor).HasComponent<UniverseSimHealth>());

			// The declared boundary applies every queued command once.
			Assert.AreEqual(2, universe.DrainStructuralCommands());
			Assert.AreEqual(0, universe.PendingStructuralCommands);

			Assert.IsTrue(universe.HasMembership(entity, PresentationDomain));
			universe.TryResolveLive(entity, SimulationDomain, out simDescriptor);
			Assert.IsTrue(ComponentsOf(simDescriptor).HasComponent<UniverseSimHealth>());
			Assert.AreEqual(5, HealthValueOf(simDescriptor));

			// A second drain is a no-op: the commands applied exactly once.
			Assert.AreEqual(0, universe.DrainStructuralCommands());
			universe.TryResolveLive(entity, SimulationDomain, out simDescriptor);
			Assert.AreEqual(5, HealthValueOf(simDescriptor));
		}

		[Test]
		public void Drain_ProcessesCommandsInFifoOrder()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);
			universe.TryRegisterComponentOwnership(typeof(UniverseSimHealth), SimulationDomain);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var x, out _);
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var y, out _);

			// One drain, one queue: X adds then removes (absent afterwards);
			// Y's removal finds nothing and is rejected, then its add lands.
			universe.QueueAddComponent(
				x, SimulationDomain,
				ComponentOverride.Create(new UniverseSimHealth { Value = 5 }));
			universe.QueueRemoveComponent(x, SimulationDomain, typeof(UniverseSimHealth));
			universe.QueueRemoveComponent(y, SimulationDomain, typeof(UniverseSimHealth));
			universe.QueueAddComponent(
				y, SimulationDomain,
				ComponentOverride.Create(new UniverseSimHealth { Value = 7 }));

			Assert.AreEqual(3, universe.DrainStructuralCommands());

			universe.TryResolveLive(x, SimulationDomain, out var xDescriptor);
			Assert.IsFalse(ComponentsOf(xDescriptor).HasComponent<UniverseSimHealth>());
			universe.TryResolveLive(y, SimulationDomain, out var yDescriptor);
			Assert.IsTrue(ComponentsOf(yDescriptor).HasComponent<UniverseSimHealth>());
			Assert.AreEqual(7, HealthValueOf(yDescriptor));
		}

		[Test]
		public void QueuedDespawn_WithRecycledReference_IsRejectedAtPlayback()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var original, out _);
			universe.TryAttachDomain(original, PresentationDomain);

			// Queue the despawn, then synchronously despawn and recycle the
			// slot before the drain.
			universe.QueueDespawn(original);
			Assert.IsTrue(universe.TryDespawnCanonical(original));
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var replacement, out _);
			universe.TryAttachDomain(replacement, PresentationDomain);

			// Playback rejects the stale reference; the recycled replacement
			// and its membership are untouched.
			Assert.AreEqual(0, universe.DrainStructuralCommands());
			Assert.AreEqual(0, universe.PendingStructuralCommands);
			Assert.IsTrue(universe.IsCanonicalAlive(replacement));
			Assert.IsTrue(universe.HasMembership(replacement, PresentationDomain));
			Assert.IsTrue(universe.TryResolveLive(replacement, PresentationDomain, out _));
			Assert.AreEqual(1, presentation.AllEntities.Count());
		}

		// ------------------------------------------------------------------
		// Attach idempotency.
		// ------------------------------------------------------------------

		[Test]
		public void QueuedAttach_IsIdempotentForSameOperationId()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			universe.QueueAttachDomain(entity, PresentationDomain, 42);
			Assert.AreEqual(1, universe.DrainStructuralCommands());
			universe.TryGetMembership(entity, PresentationDomain, out var first);
			Assert.AreEqual(1, presentation.AllEntities.Count());

			// Redelivery of the same operation id is a successful no-op: no
			// second domain entity, same membership.
			universe.QueueAttachDomain(entity, PresentationDomain, 42);
			Assert.AreEqual(1, universe.DrainStructuralCommands());
			universe.TryGetMembership(entity, PresentationDomain, out var afterRedelivery);
			Assert.AreEqual(first.DomainRef, afterRedelivery.DomainRef);
			Assert.AreEqual(first.OperationToken, afterRedelivery.OperationToken);
			Assert.AreEqual(1, presentation.AllEntities.Count());
		}

		[Test]
		public void QueuedAttach_WithDifferentOperationId_WhileAttached_IsRejected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			universe.QueueAttachDomain(entity, PresentationDomain, 42);
			universe.DrainStructuralCommands();
			universe.TryGetMembership(entity, PresentationDomain, out var first);

			universe.QueueAttachDomain(entity, PresentationDomain, 43);
			Assert.AreEqual(0, universe.DrainStructuralCommands());

			universe.TryGetMembership(entity, PresentationDomain, out var afterDuplicate);
			Assert.AreEqual(first.DomainRef, afterDuplicate.DomainRef);
			Assert.AreEqual(first.OperationToken, afterDuplicate.OperationToken);
			Assert.AreEqual(1, presentation.AllEntities.Count());
		}

		[Test]
		public void QueuedAttach_ReplayedAfterRetirement_IsAFreshAttach()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			universe.QueueAttachDomain(entity, PresentationDomain, 42);
			universe.DrainStructuralCommands();
			universe.TryGetMembership(entity, PresentationDomain, out var first);

			// The idempotency window is the membership's lifetime: retiring
			// the membership ends it, and the replayed operation id is then an
			// ordinary fresh attach — no duplicate domain entity exists.
			universe.TryDetachDomain(entity, PresentationDomain);
			universe.QueueAttachDomain(entity, PresentationDomain, 42);
			Assert.AreEqual(1, universe.DrainStructuralCommands());

			universe.TryGetMembership(entity, PresentationDomain, out var fresh);
			Assert.Greater(fresh.OperationToken, first.OperationToken);
			Assert.AreEqual(1, presentation.AllEntities.Count());
			Assert.IsTrue(universe.TryResolveLive(entity, PresentationDomain, out _));
		}

		[Test]
		public void QueuedAttach_RedeliveryDuringDeferredDetach_IsRejected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			universe.QueueAttachDomain(entity, PresentationDomain, 42);
			Assert.AreEqual(1, universe.DrainStructuralCommands());
			universe.TryGetMembership(entity, PresentationDomain, out var attached);

			// The membership begins a deferred detach: it is no longer live,
			// so the idempotent redelivery of the same operation id is a
			// rejected duplicate — it must not claim success over a
			// membership being retired.
			Assert.IsTrue(universe.TryBeginDeferredDetach(entity, PresentationDomain));
			universe.QueueAttachDomain(entity, PresentationDomain, 42);
			Assert.AreEqual(0, universe.DrainStructuralCommands());

			universe.TryGetMembership(entity, PresentationDomain, out var detaching);
			Assert.AreEqual(EDomainMembershipState.DETACHING, detaching.State);
			Assert.AreEqual(1, presentation.AllEntities.Count());

			// Completing the detach retires the membership and the ledger
			// entry together; a later replay is a fresh attach.
			Assert.IsTrue(universe.TryCompleteDeferredDetach(
				entity, PresentationDomain, attached.OperationToken));
			universe.QueueAttachDomain(entity, PresentationDomain, 42);
			Assert.AreEqual(1, universe.DrainStructuralCommands());
			universe.TryGetMembership(entity, PresentationDomain, out var fresh);
			Assert.Greater(fresh.OperationToken, attached.OperationToken);
		}

		// ------------------------------------------------------------------
		// Spawn and component command playback.
		// ------------------------------------------------------------------

		[Test]
		public void QueuedSpawn_CreatesCanonicalEntityAtDrain_AndRejectsInvalidRequests()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.QueueSpawn(new SpawnRequest(), SimulationDomain);
			Assert.AreEqual(0, universe.CanonicalEntities.Count());

			Assert.AreEqual(1, universe.DrainStructuralCommands());
			Assert.AreEqual(1, universe.CanonicalEntities.Count());
			var spawned = universe.CanonicalEntities.First();
			Assert.IsTrue(universe.IsCanonicalAlive(spawned));
			Assert.IsTrue(universe.TryResolveLive(spawned, SimulationDomain, out _));

			// Playback applies the spawn policies honestly: a VisualOnly
			// scope and a foreign world are rejected and create nothing.
			universe.QueueSpawn(
				new SpawnRequest().WithScope(EEntityScope.VISUAL_ONLY), SimulationDomain);
			universe.QueueSpawn(new SpawnRequest().WithWorldId(99), SimulationDomain);
			Assert.AreEqual(0, universe.DrainStructuralCommands());
			Assert.AreEqual(1, universe.CanonicalEntities.Count());
			Assert.AreEqual(1, simulation.AllEntities.Count());
		}

		[Test]
		public void QueuedComponentCommands_RequireDomainOwnership()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);
			universe.TryRegisterComponentOwnership(typeof(UniverseSimHealth), SimulationDomain);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);

			// Unowned type in the owning domain: rejected. Health owned by the
			// simulation domain: commands targeting the presentation domain
			// are rejected (authoritative mutation only in the owning domain),
			// while the simulation-domain command lands.
			universe.QueueAddComponent(
				entity, SimulationDomain,
				ComponentOverride.Create(new UniverseChurnA { A = 1 }));
			universe.QueueAddComponent(
				entity, PresentationDomain,
				ComponentOverride.Create(new UniverseSimHealth { Value = 5 }));
			universe.QueueRemoveComponent(entity, PresentationDomain, typeof(UniverseSimHealth));
			universe.QueueAddComponent(
				entity, SimulationDomain,
				ComponentOverride.Create(new UniverseSimHealth { Value = 5 }));

			Assert.AreEqual(1, universe.DrainStructuralCommands());

			universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor);
			Assert.IsTrue(ComponentsOf(simDescriptor).HasComponent<UniverseSimHealth>());
			Assert.AreEqual(5, HealthValueOf(simDescriptor));
			universe.TryResolveLive(entity, PresentationDomain, out var presentationDescriptor);
			Assert.IsFalse(ComponentsOf(presentationDescriptor).HasComponent<UniverseSimHealth>());
		}

		[Test]
		public void QueuedRemoveComponent_AbsentComponent_IsRejected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);
			universe.TryRegisterComponentOwnership(typeof(UniverseSimHealth), SimulationDomain);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			universe.QueueRemoveComponent(entity, SimulationDomain, typeof(UniverseSimHealth));
			Assert.AreEqual(0, universe.DrainStructuralCommands());
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			Assert.IsFalse(ComponentsOf(descriptor).HasComponent<UniverseSimHealth>());
		}

		[Test]
		public void QueuedAttach_ToCreatingMembership_IsRejected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryBeginDeferredAttach(entity, PresentationDomain, out var token);

			// A queued attach cannot complete or duplicate an in-progress
			// deferred attach.
			universe.QueueAttachDomain(entity, PresentationDomain, 7);
			Assert.AreEqual(0, universe.DrainStructuralCommands());
			universe.TryGetMembership(entity, PresentationDomain, out var pending);
			Assert.AreEqual(EDomainMembershipState.CREATING, pending.State);
			Assert.AreEqual(token, pending.OperationToken);
			Assert.AreEqual(0, presentation.AllEntities.Count());
		}

		[Test]
		public void QueuedAttach_ToNativelyDeadCanonical_IsRejected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			simulation.World.Destroy(((ArchECSEntityDescriptor)descriptor).Entity);

			// The membership record survives native destruction (reconciliation
			// semantics), but the canonical entity is no longer alive, so the
			// queued attach is rejected honestly.
			universe.QueueAttachDomain(entity, PresentationDomain, 1);
			Assert.AreEqual(0, universe.DrainStructuralCommands());
			Assert.IsFalse(universe.IsCanonicalAlive(entity));
			Assert.IsFalse(universe.HasMembership(entity, PresentationDomain));
			Assert.AreEqual(0, presentation.AllEntities.Count());
		}

		[Test]
		public void QueuedDetach_OfPrimary_IsRejectedAtPlayback()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			universe.QueueDetachDomain(entity, SimulationDomain);
			Assert.AreEqual(0, universe.DrainStructuralCommands());
			Assert.IsTrue(universe.IsCanonicalAlive(entity));
			Assert.IsTrue(universe.HasMembership(entity, SimulationDomain));
		}

		[Test]
		public void QueuedCommandsWithStaleOrForeignReferences_AreRejected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);
			universe.TryRegisterComponentOwnership(typeof(UniverseSimHealth), SimulationDomain);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var original, out _);
			universe.TryDespawnCanonical(original);
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var replacement, out _);
			universe.TryAttachDomain(replacement, PresentationDomain);

			var foreign = new UniverseEntityRef(replacement.Id, replacement.Generation, ProofUniverseId + 50);

			universe.QueueDespawn(original);
			universe.QueueAttachDomain(original, PresentationDomain, 1);
			universe.QueueDetachDomain(original, PresentationDomain);
			universe.QueueAddComponent(
				original, SimulationDomain,
				ComponentOverride.Create(new UniverseSimHealth { Value = 5 }));
			universe.QueueRemoveComponent(original, SimulationDomain, typeof(UniverseSimHealth));
			universe.QueueDespawn(foreign);
			universe.QueueAttachDomain(foreign, PresentationDomain, 2);

			Assert.AreEqual(0, universe.DrainStructuralCommands());
			Assert.AreEqual(0, universe.PendingStructuralCommands);
			Assert.IsTrue(universe.IsCanonicalAlive(replacement));
			Assert.IsTrue(universe.HasMembership(replacement, PresentationDomain));
			Assert.IsTrue(universe.TryResolveLive(replacement, SimulationDomain, out _));
		}

		// ------------------------------------------------------------------
		// Catch-up budget and boundary behavior.
		// ------------------------------------------------------------------

		[Test]
		public void Drain_CatchUpBudget_DefersOverflowInFifoOrder()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId, 2);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			var entities = new System.Collections.Generic.List<UniverseEntityRef>();
			for (int i = 0; i < 5; i++)
			{
				Assert.IsTrue(universe.TrySpawnCanonical(
					new SpawnRequest(), SimulationDomain, out var entity, out _));
				entities.Add(entity);
			}

			foreach (var entity in entities)
				universe.QueueDespawn(entity);

			Assert.AreEqual(5, universe.PendingStructuralCommands);

			// The budget bounds one drain; overflow defers, never drops.
			Assert.AreEqual(2, universe.DrainStructuralCommands());
			Assert.AreEqual(3, universe.PendingStructuralCommands);
			Assert.IsFalse(universe.IsCanonicalAlive(entities[0]));
			Assert.IsFalse(universe.IsCanonicalAlive(entities[1]));
			Assert.IsTrue(universe.IsCanonicalAlive(entities[2]));

			Assert.AreEqual(2, universe.DrainStructuralCommands());
			Assert.AreEqual(1, universe.PendingStructuralCommands);
			Assert.IsFalse(universe.IsCanonicalAlive(entities[3]));

			Assert.AreEqual(1, universe.DrainStructuralCommands());
			Assert.AreEqual(0, universe.PendingStructuralCommands);
			Assert.IsFalse(universe.IsCanonicalAlive(entities[4]));
		}

		[Test]
		public void Drain_OnEmptyQueue_IsNoOp()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			Assert.AreEqual(0, universe.PendingStructuralCommands);
			Assert.AreEqual(0, universe.DrainStructuralCommands());
		}

		[Test]
		public void QueueMethods_ValidateArgumentsAndDomains()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			Assert.Throws<ArgumentException>(() => new EntityUniverse(0));
			Assert.Throws<ArgumentException>(() => new EntityUniverse(ProofUniverseId, 0));
			Assert.Throws<ArgumentNullException>(
				() => universe.QueueSpawn(null, SimulationDomain));
			Assert.Throws<ArgumentNullException>(
				() => universe.QueueAddComponent(entity, SimulationDomain, null));
			Assert.Throws<ArgumentNullException>(
				() => universe.QueueRemoveComponent(entity, SimulationDomain, null));
			Assert.Throws<InvalidOperationException>(
				() => universe.QueueSpawn(new SpawnRequest(), 999));
			Assert.Throws<InvalidOperationException>(
				() => universe.QueueAttachDomain(entity, 999, 1));
			Assert.Throws<InvalidOperationException>(
				() => universe.QueueDetachDomain(entity, 999));
			Assert.Throws<InvalidOperationException>(
				() => universe.QueueAddComponent(
					entity, 999, ComponentOverride.Create(new UniverseSimHealth { Value = 1 })));
			Assert.Throws<InvalidOperationException>(
				() => universe.QueueRemoveComponent(entity, 999, typeof(UniverseSimHealth)));

			Assert.AreEqual(0, universe.PendingStructuralCommands);
		}

		[Test]
		public void QueueingAfterDispose_Throws_AndDrainReturnsZero()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			universe.Dispose();

			Assert.Throws<ObjectDisposedException>(
				() => universe.QueueSpawn(new SpawnRequest(), SimulationDomain));
			Assert.Throws<ObjectDisposedException>(() => universe.QueueDespawn(entity));
			Assert.Throws<ObjectDisposedException>(
				() => universe.QueueAttachDomain(entity, PresentationDomain, 1));
			Assert.Throws<ObjectDisposedException>(
				() => universe.QueueDetachDomain(entity, PresentationDomain));
			Assert.Throws<ObjectDisposedException>(
				() => universe.QueueAddComponent(
					entity, SimulationDomain,
					ComponentOverride.Create(new UniverseSimHealth { Value = 1 })));
			Assert.Throws<ObjectDisposedException>(
				() => universe.QueueRemoveComponent(entity, SimulationDomain, typeof(UniverseSimHealth)));

			// The queue was cleared with the universe and draining is honest.
			Assert.AreEqual(0, universe.PendingStructuralCommands);
			Assert.AreEqual(0, universe.DrainStructuralCommands());
		}
	}
}