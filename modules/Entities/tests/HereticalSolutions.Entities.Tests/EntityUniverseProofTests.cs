using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using Arch.Core;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>Simulation-domain struct component for the universe proof.</summary>
	public struct UniverseSimHealth
	{
		public int Value;
	}

	/// <summary>Simulation-domain struct component for the query-isolation probe.</summary>
	public struct UniverseSimVelocity
	{
		public float X;
		public float Y;
	}

	/// <summary>Presentation-domain struct component for the bridge mirror.</summary>
	public struct UniverseRenderTransform
	{
		public float X;
		public float Y;
		public float Z;
	}

	/// <summary>Presentation-domain struct component for the churn probe.</summary>
	public struct UniverseRenderMesh
	{
		public int Slot;
	}

	/// <summary>Presentation-only churn component A.</summary>
	public struct UniverseChurnA
	{
		public int A;
	}

	/// <summary>Presentation-only churn component B.</summary>
	public struct UniverseChurnB
	{
		public int B;
	}

	/// <summary>
	/// Minimal entity universe proof over two REAL Arch backend managers (two
	/// separate Arch worlds): canonical spawn/resolve/despawn, eager primary
	/// membership plus one explicit secondary membership, generation-safe
	/// canonical identity, ownership registration, scope and world-routing
	/// policies, the bridge integrated as the projection primitive, and the
	/// adversarial boundaries (stale tokens, despawn ordering, idempotency,
	/// resolution honesty, ownership conflicts, compensation).
	/// </summary>
	public class EntityUniverseProofTests
	{
		private const int SimulationDomain = 1;

		private const int PresentationDomain = 2;

		private const int ProofUniverseId = 1;

		private static IEntityWithComponents ComponentsOf(IEntityDescriptor descriptor)
		{
			return (IEntityWithComponents)descriptor;
		}

		private static List<Type> ComponentTypesOf(IEntityDescriptor descriptor)
		{
			return ((IDebuggableEntityDescriptor)descriptor).AllComponentTypes.ToList();
		}

		private static EntityUniverse CreateProofUniverse(
			out ArchECSEntityManager simulation,
			out ArchECSEntityManager presentation)
		{
			simulation = new ArchECSEntityManager(worldId: 0);
			presentation = new ArchECSEntityManager(worldId: 1);

			var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			return universe;
		}

		// ------------------------------------------------------------------
		// Acceptance test 1: one canonical entity resolves to distinct native
		// entities in two worlds.
		// ------------------------------------------------------------------

		[Test]
		public void CanonicalEntity_ResolvesToDistinctNativeEntitiesInTwoDomains()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			Assert.IsTrue(universe.TrySpawnCanonical(
				new SpawnRequest(), SimulationDomain, out var entity, out var error));
			Assert.AreEqual(SpawnError.None.FailedStage, error.FailedStage);
			Assert.IsTrue(entity.IsValid);
			Assert.IsTrue(universe.IsCanonicalAlive(entity));

			Assert.IsTrue(universe.TryAttachDomain(entity, PresentationDomain));

			Assert.IsTrue(universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor));
			Assert.IsTrue(universe.TryResolveLive(entity, PresentationDomain, out var presentationDescriptor));

			Assert.AreEqual(0, simDescriptor.Ref.WorldId,
				"The primary domain reference is stamped with the simulation world");
			Assert.AreEqual(1, presentationDescriptor.Ref.WorldId,
				"The secondary domain reference is stamped with the presentation world");
			Assert.AreNotEqual(simDescriptor.Ref, presentationDescriptor.Ref);
			Assert.IsTrue(simDescriptor.IsAlive);
			Assert.IsTrue(presentationDescriptor.IsAlive);

			Assert.IsFalse(simulation.HasEntity(presentationDescriptor.Ref),
				"The presentation reference is foreign to the simulation manager");
			Assert.IsFalse(presentation.HasEntity(simDescriptor.Ref),
				"The simulation reference is foreign to the presentation manager");
		}

		// ------------------------------------------------------------------
		// Acceptance test 2: despawn removes both memberships and mappings.
		// ------------------------------------------------------------------

		[Test]
		public void DespawnCanonical_RemovesBothMembershipsAndDomainRegistrations()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);

			universe.TryGetMembership(entity, SimulationDomain, out var simMembership);
			universe.TryGetMembership(entity, PresentationDomain, out var presentationMembership);

			Assert.IsTrue(universe.TryDespawnCanonical(entity));

			Assert.IsFalse(universe.HasMembership(entity, SimulationDomain));
			Assert.IsFalse(universe.HasMembership(entity, PresentationDomain));
			Assert.IsFalse(universe.TryGetMembership(entity, SimulationDomain, out _));
			Assert.IsFalse(universe.TryGetMembership(entity, PresentationDomain, out _));
			Assert.IsFalse(universe.IsCanonicalRegistered(entity));
			Assert.IsFalse(universe.IsCanonicalAlive(entity));
			Assert.IsFalse(universe.TryResolveLive(entity, SimulationDomain, out _));
			Assert.IsFalse(universe.TryResolveLive(entity, PresentationDomain, out _));

			Assert.IsFalse(simulation.IsRegistered(simMembership.DomainRef),
				"The simulation domain registration must be removed");
			Assert.IsFalse(presentation.IsRegistered(presentationMembership.DomainRef),
				"The presentation domain registration must be removed");
		}

		// ------------------------------------------------------------------
		// Acceptance test 3: numeric ID reuse with a new generation does not
		// resolve old references.
		// ------------------------------------------------------------------

		[Test]
		public void CanonicalSlotReuse_NewGeneration_NeverResolvesOldReference()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var first, out _);
			Assert.IsTrue(universe.TryDespawnCanonical(first));

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var second, out _);

			Assert.AreEqual(first.Id, second.Id, "The canonical slot id is reused");
			Assert.AreEqual(first.Generation + 1, second.Generation,
				"The generation must advance on recycling");

			Assert.IsFalse(universe.IsCanonicalRegistered(first));
			Assert.IsFalse(universe.IsCanonicalAlive(first));
			Assert.IsFalse(universe.HasMembership(first, SimulationDomain));
			Assert.IsFalse(universe.TryResolveLive(first, SimulationDomain, out _));
			Assert.IsFalse(universe.TryDespawnCanonical(first),
				"A stale despawn is an honest false, not a second destruction");

			Assert.IsTrue(universe.IsCanonicalAlive(second));
			Assert.IsTrue(universe.TryResolveLive(second, SimulationDomain, out _));
		}

		// ------------------------------------------------------------------
		// Acceptance test 4: presentation-only component churn does not change
		// simulation archetype/entity state (storage isolation).
		// ------------------------------------------------------------------

		[Test]
		public void PresentationComponentChurn_LeavesSimulationWorldStateUnaffected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			Assert.IsFalse(ReferenceEquals(simulation.World, presentation.World),
				"The proof runs over two separate Arch worlds");

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);

			universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor);
			universe.TryResolveLive(entity, PresentationDomain, out var presentationDescriptor);

			ComponentsOf(simDescriptor).TryAddComponent(new UniverseSimHealth { Value = 5 });

			var simTypesBefore = ComponentTypesOf(simDescriptor);
			int simQueryBefore = CountQuery(simulation, typeof(UniverseSimHealth));
			var presentationTypesBefore = ComponentTypesOf(presentationDescriptor);

			// Churn the presentation entity: add and remove presentation-only
			// component types repeatedly, verifying each change lands in the
			// presentation world.
			for (int pass = 0; pass < 3; pass++)
			{
				Assert.IsTrue(ComponentsOf(presentationDescriptor)
					.TryAddComponent(new UniverseRenderTransform { X = pass, Y = pass, Z = pass }));
				Assert.IsTrue(ComponentsOf(presentationDescriptor)
					.TryAddComponent(new UniverseRenderMesh { Slot = pass }));
				Assert.IsTrue(ComponentsOf(presentationDescriptor)
					.TryAddComponent(new UniverseChurnA { A = pass }));
				Assert.IsTrue(ComponentsOf(presentationDescriptor)
					.TryAddComponent(new UniverseChurnB { B = pass }));

				Assert.AreEqual(1, CountQuery(presentation, typeof(UniverseRenderTransform)));
				Assert.AreEqual(1, CountQuery(presentation, typeof(UniverseRenderMesh)));
				Assert.AreEqual(1, CountQuery(presentation, typeof(UniverseChurnA)));
				Assert.AreEqual(1, CountQuery(presentation, typeof(UniverseChurnB)));
				Assert.AreEqual(0, CountQuery(simulation, typeof(UniverseChurnA)),
					"Presentation components never exist in the simulation world");

				Assert.IsTrue(ComponentsOf(presentationDescriptor)
					.TryRemoveComponent<UniverseRenderTransform>());
				Assert.IsTrue(ComponentsOf(presentationDescriptor)
					.TryRemoveComponent<UniverseRenderMesh>());
				Assert.IsTrue(ComponentsOf(presentationDescriptor)
					.TryRemoveComponent<UniverseChurnA>());
				Assert.IsTrue(ComponentsOf(presentationDescriptor)
					.TryRemoveComponent<UniverseChurnB>());

				Assert.AreEqual(0, CountQuery(presentation, typeof(UniverseRenderTransform)));
				Assert.AreEqual(0, CountQuery(presentation, typeof(UniverseChurnB)));
			}

			// The simulation entity's component set is exactly unchanged — an
			// Arch entity's archetype is determined by its component set, so an
			// unchanged set over an untouched world means an unchanged
			// archetype.
			Assert.AreEqual(simTypesBefore, ComponentTypesOf(simDescriptor),
				"The simulation component set must be unaffected by presentation churn");
			Assert.AreEqual(simQueryBefore, CountQuery(simulation, typeof(UniverseSimHealth)));
			Assert.IsTrue(simulation.HasEntity(simDescriptor.Ref));
			Assert.IsTrue(simDescriptor.IsAlive);
			Assert.IsFalse(presentationTypesBefore.Contains(typeof(UniverseRenderTransform)),
				"The presentation churn actually changed the presentation entity");
		}

		private static int CountQuery(ArchECSEntityManager manager, Type componentType)
		{
			int count = 0;

			if (componentType == typeof(UniverseSimHealth))
				manager.World.Query(new QueryDescription().WithAll<UniverseSimHealth>(),
					(Entity _) => count++);
			else if (componentType == typeof(UniverseRenderTransform))
				manager.World.Query(new QueryDescription().WithAll<UniverseRenderTransform>(),
					(Entity _) => count++);
			else if (componentType == typeof(UniverseRenderMesh))
				manager.World.Query(new QueryDescription().WithAll<UniverseRenderMesh>(),
					(Entity _) => count++);
			else if (componentType == typeof(UniverseChurnA))
				manager.World.Query(new QueryDescription().WithAll<UniverseChurnA>(),
					(Entity _) => count++);
			else if (componentType == typeof(UniverseChurnB))
				manager.World.Query(new QueryDescription().WithAll<UniverseChurnB>(),
					(Entity _) => count++);
			else
				throw new ArgumentException($"No query mapping for {componentType}.", nameof(componentType));

			return count;
		}

		// ------------------------------------------------------------------
		// Acceptance test 5: domain-local typed queries work without a fake
		// global join (cross-domain access is explicit random access).
		// ------------------------------------------------------------------

		[Test]
		public void DomainLocalTypedQueries_NeverCrossWorlds()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);

			universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor);
			universe.TryResolveLive(entity, PresentationDomain, out var presentationDescriptor);

			ComponentsOf(simDescriptor).TryAddComponent(new UniverseSimHealth { Value = 1 });
			ComponentsOf(simDescriptor).TryAddComponent(new UniverseSimVelocity { X = 2, Y = 3 });
			ComponentsOf(presentationDescriptor).TryAddComponent(new UniverseRenderTransform { X = 4, Y = 5, Z = 6 });

			Assert.AreEqual(1, CountQuery(simulation, typeof(UniverseSimHealth)),
				"The simulation-world query sees its own domain entity");
			Assert.AreEqual(0, CountQuery(simulation, typeof(UniverseRenderTransform)),
				"The simulation-world query never sees presentation components");
			Assert.AreEqual(1, CountQuery(presentation, typeof(UniverseRenderTransform)),
				"The presentation-world query sees its own domain entity");
			Assert.AreEqual(0, CountQuery(presentation, typeof(UniverseSimHealth)),
				"The presentation-world query never sees simulation components");

			// Cross-domain access is explicit random access through the
			// universe, not a joined query.
			Assert.IsTrue(universe.TryResolveLive(entity, PresentationDomain, out var crossAccess));
			Assert.IsTrue(crossAccess.IsAlive);
			Assert.IsTrue(ComponentsOf(crossAccess).TryGetComponent<UniverseRenderTransform>(out var rendered));
			Assert.AreEqual(4, rendered.X);
		}

		// ------------------------------------------------------------------
		// Acceptance test 6: cross-domain resolution validates target
		// generation and liveness.
		// ------------------------------------------------------------------

		[Test]
		public void CrossDomainResolution_ValidatesGenerationAndLiveness()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);

			universe.TryResolveLive(entity, PresentationDomain, out var presentationDescriptor);
			var firstDomainRef = presentationDescriptor.Ref;

			// Destroy the presentation entity directly through its world:
			// resolution must fail on liveness while the canonical entity and
			// its primary membership stay intact.
			presentation.World.Destroy(((ArchECSEntityDescriptor)presentationDescriptor).Entity);

			Assert.IsFalse(universe.TryResolveLive(entity, PresentationDomain, out _),
				"A natively destroyed domain entity must not resolve");
			Assert.IsTrue(universe.IsCanonicalAlive(entity));
			Assert.IsTrue(universe.IsCanonicalRegistered(entity));
			Assert.IsFalse(universe.TryAttachDomain(entity, PresentationDomain),
				"The surviving membership record blocks a duplicate attach");

			// Detach reconciles the dead membership; re-attach produces a fresh
			// domain entity whose reference differs from the dead one.
			Assert.IsTrue(universe.TryDetachDomain(entity, PresentationDomain));
			Assert.IsFalse(universe.HasMembership(entity, PresentationDomain));
			Assert.IsFalse(presentation.IsRegistered(firstDomainRef),
				"The reconciled dead registration is removed");

			Assert.IsTrue(universe.TryAttachDomain(entity, PresentationDomain));
			universe.TryGetMembership(entity, PresentationDomain, out var reborn);
			Assert.AreNotEqual(firstDomainRef, reborn.DomainRef,
				"The reborn membership carries a fresh full reference");
			Assert.IsFalse(presentation.HasEntity(firstDomainRef),
				"The dead reference never resolves after recycling");
			Assert.IsTrue(universe.TryResolveLive(entity, PresentationDomain, out var rebornDescriptor));
			Assert.AreEqual(reborn.DomainRef, rebornDescriptor.Ref);
		}

		// ------------------------------------------------------------------
		// Acceptance test 7: failed secondary membership creation performs full
		// compensation — no partial state, no partial canonical entity.
		// ------------------------------------------------------------------

		[Test]
		public void FailedSecondaryAttach_LeavesNoPartialState()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			// A duplicate attach never creates a second domain entity.
			Assert.IsTrue(universe.TryAttachDomain(entity, PresentationDomain));
			int registrationsBefore = presentation.AllEntities.Count();
			Assert.IsFalse(universe.TryAttachDomain(entity, PresentationDomain));
			Assert.AreEqual(registrationsBefore, presentation.AllEntities.Count(),
				"A rejected duplicate attach creates no domain entity");

			// Clean state: detach the membership, then fail the domain spawn.
			Assert.IsTrue(universe.TryDetachDomain(entity, PresentationDomain));
			Assert.IsFalse(universe.HasMembership(entity, PresentationDomain));

			// A domain whose manager is disposed fails the domain spawn: the
			// membership is not committed and the canonical entity is intact.
			presentation.Dispose();
			Assert.IsFalse(universe.TryAttachDomain(entity, PresentationDomain));

			Assert.IsFalse(universe.HasMembership(entity, PresentationDomain),
				"The failed attach commits no membership");
			Assert.IsTrue(universe.IsCanonicalAlive(entity));
			Assert.IsTrue(universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor));
			Assert.IsTrue(simDescriptor.IsAlive);
		}

		[Test]
		public void FailedCanonicalSpawn_LeavesNoPartialCanonicalEntity()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			int registrationsBefore = simulation.AllEntities.Count();

			// An ownership-conflicting override fails before any domain spawn.
			Assert.IsTrue(universe.TryRegisterComponentOwnership(
				typeof(UniverseRenderMesh), PresentationDomain));
			Assert.IsFalse(universe.TrySpawnCanonical(
				new SpawnRequest().WithOverride(
					ComponentOverride.Create(new UniverseRenderMesh { Slot = 1 })),
				SimulationDomain, out var rejected, out var error));
			Assert.AreEqual(ESpawnStage.VALIDATION, error.FailedStage);
			Assert.IsFalse(rejected.IsValid);
			Assert.AreEqual(registrationsBefore, simulation.AllEntities.Count(),
				"A rejected spawn creates no domain entity");

			// An unregistered override type fails before any domain spawn.
			Assert.IsFalse(universe.TrySpawnCanonical(
				new SpawnRequest().WithOverride(
					ComponentOverride.Create(new UniverseChurnA { A = 1 })),
				SimulationDomain, out var rejectedUnowned, out var unownedError));
			Assert.AreEqual(ESpawnStage.VALIDATION, unownedError.FailedStage);
			Assert.IsFalse(rejectedUnowned.IsValid);
			Assert.AreEqual(registrationsBefore, simulation.AllEntities.Count());

			// The allocator is not corrupted: a valid spawn still works.
			Assert.IsTrue(universe.TryRegisterComponentOwnership(
				typeof(UniverseSimHealth), SimulationDomain));
			Assert.IsTrue(universe.TrySpawnCanonical(
				new SpawnRequest().WithOverride(
					ComponentOverride.Create(new UniverseSimHealth { Value = 2 })),
				SimulationDomain, out var accepted, out _));
			Assert.IsTrue(universe.IsCanonicalAlive(accepted));
			Assert.AreEqual(registrationsBefore + 1, simulation.AllEntities.Count());
		}

		// ------------------------------------------------------------------
		// Acceptance test 8: SpawnRequest.Scope is retained and used by the
		// defined universe policies.
		// ------------------------------------------------------------------

		[Test]
		public void SpawnScope_RetainedAndEnforcedByUniversePolicies()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			Assert.IsTrue(universe.TrySpawnCanonical(
				new SpawnRequest().WithScope(EEntityScope.LOCAL_SIM),
				SimulationDomain, out var localSim, out _));
			Assert.IsTrue(universe.TryGetCanonicalEntityScope(localSim, out var scope));
			Assert.AreEqual(EEntityScope.LOCAL_SIM, scope);

			Assert.IsTrue(universe.TrySpawnCanonical(
				new SpawnRequest(), SimulationDomain, out var replicated, out _));
			Assert.IsTrue(universe.TryGetCanonicalEntityScope(replicated, out scope));
			Assert.AreEqual(EEntityScope.REPLICATED, scope,
				"The default scope is retained");

			// Policy: a VisualOnly scope cannot carry an eager authority
			// membership — canonical spawn rejects it.
			Assert.IsFalse(universe.TrySpawnCanonical(
				new SpawnRequest().WithScope(EEntityScope.VISUAL_ONLY),
				SimulationDomain, out var visual, out var visualError));
			Assert.IsFalse(visual.IsValid);
			Assert.AreEqual(ESpawnStage.VALIDATION, visualError.FailedStage);
			Assert.IsTrue(visualError.Reason.Contains("VisualOnly"), visualError.Reason);

			// Policy: a world-qualified request must name the routed domain's
			// world — routing is never silently redirected.
			Assert.IsFalse(universe.TrySpawnCanonical(
				new SpawnRequest().WithWorldId(1), SimulationDomain, out _, out var mismatch));
			Assert.AreEqual(ESpawnStage.VALIDATION, mismatch.FailedStage);
			Assert.IsTrue(mismatch.Reason.Contains("world"), mismatch.Reason);

			Assert.IsTrue(universe.TrySpawnCanonical(
				new SpawnRequest().WithWorldId(0), SimulationDomain, out var matching, out _));
			Assert.IsTrue(universe.IsCanonicalAlive(matching));
		}

		// ------------------------------------------------------------------
		// Acceptance test 9: domain routing is real; no unused WorldId placebo.
		// ------------------------------------------------------------------

		[Test]
		public void DomainRouting_IsReal_NotAWorldIdPlacebo()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			// The primary domain is the declared routing target: spawning with
			// the presentation domain as primary lands in world 1 only.
			Assert.IsTrue(universe.TrySpawnCanonical(
				new SpawnRequest(), PresentationDomain, out var entity, out _));
			Assert.IsTrue(universe.HasMembership(entity, PresentationDomain));
			Assert.IsFalse(universe.HasMembership(entity, SimulationDomain),
				"The simulation domain holds no membership for this entity");
			Assert.IsFalse(universe.TryResolveLive(entity, SimulationDomain, out _));

			universe.TryResolveLive(entity, PresentationDomain, out var primary);
			Assert.AreEqual(1, primary.Ref.WorldId);
			Assert.IsTrue(presentation.IsRegistered(primary.Ref));
			Assert.IsFalse(simulation.IsRegistered(primary.Ref));

			// Attaching the simulation domain adds a real membership there.
			Assert.IsTrue(universe.TryAttachDomain(entity, SimulationDomain));
			universe.TryResolveLive(entity, SimulationDomain, out var attached);
			Assert.AreEqual(0, attached.Ref.WorldId);
			Assert.IsTrue(simulation.IsRegistered(attached.Ref));
		}

		// ------------------------------------------------------------------
		// Adversarial: stale membership tokens and stale references.
		// ------------------------------------------------------------------

		[Test]
		public void MembershipToken_AdvancesAcrossDetachReattach()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);

			universe.TryGetMembership(entity, PresentationDomain, out var first);
			Assert.AreEqual(EDomainMembershipState.ACTIVE, first.State);
			Assert.AreEqual(entity, first.Entity);
			Assert.AreEqual(1, first.DomainRef.WorldId);

			Assert.IsTrue(universe.TryDetachDomain(entity, PresentationDomain));
			Assert.IsTrue(universe.TryAttachDomain(entity, PresentationDomain));

			universe.TryGetMembership(entity, PresentationDomain, out var reborn);
			Assert.AreNotEqual(first.OperationToken, reborn.OperationToken,
				"A replaced membership carries a new operation token");
			Assert.IsTrue(reborn.OperationToken > first.OperationToken);
		}

		// ------------------------------------------------------------------
		// Adversarial: despawn ordering and universe-level idempotency.
		// ------------------------------------------------------------------

		[Test]
		public void DespawnIdempotency_StaleRepeatNeverDestroysARecycledReplacement()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var first, out _);
			universe.TryAttachDomain(first, PresentationDomain);
			universe.TryGetMembership(first, PresentationDomain, out var firstMembership);

			Assert.IsTrue(universe.TryDespawnCanonical(first));

			// Ordering evidence: memberships were removed and the domain
			// registrations reconciled before the canonical slot retired.
			Assert.IsFalse(universe.HasMembership(first, SimulationDomain));
			Assert.IsFalse(universe.HasMembership(first, PresentationDomain));
			Assert.IsFalse(simulation.IsRegistered(firstMembership.DomainRef));
			Assert.IsFalse(presentation.IsRegistered(firstMembership.DomainRef));

			// Idempotency: repeating the despawn with the retired reference is
			// an honest false that changes nothing.
			Assert.IsFalse(universe.TryDespawnCanonical(first));
			Assert.IsFalse(universe.TryDespawnCanonical(first));

			// A recycled replacement is untouched by the stale reference.
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var recycled, out _);
			universe.TryAttachDomain(recycled, PresentationDomain);
			universe.TryGetMembership(recycled, PresentationDomain, out var recycledMembership);

			Assert.IsFalse(universe.TryDespawnCanonical(first));
			Assert.IsTrue(universe.IsCanonicalAlive(recycled));
			Assert.IsTrue(universe.HasMembership(recycled, PresentationDomain));
			Assert.IsTrue(presentation.IsRegistered(recycledMembership.DomainRef));

			Assert.IsTrue(universe.TryDespawnCanonical(recycled));
			Assert.IsFalse(presentation.IsRegistered(recycledMembership.DomainRef));
		}

		// ------------------------------------------------------------------
		// Adversarial: resolution failure honesty (false/result, not throw).
		// ------------------------------------------------------------------

		[Test]
		public void ResolutionFailures_AreHonestFalseNotThrows()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			var stale = new UniverseEntityRef(0, 99, ProofUniverseId);
			var foreign = new UniverseEntityRef(0, 0, 2);
			var invalid = UniverseEntityRef.None;

			Assert.IsFalse(universe.TryResolveLive(invalid, SimulationDomain, out var noneDescriptor));
			Assert.IsNull(noneDescriptor);
			Assert.IsFalse(universe.TryResolveLive(stale, SimulationDomain, out var staleDescriptor));
			Assert.IsNull(staleDescriptor);
			Assert.IsFalse(universe.TryResolveLive(foreign, SimulationDomain, out _));
			Assert.IsFalse(universe.HasMembership(stale, SimulationDomain));
			Assert.IsFalse(universe.TryGetMembership(foreign, SimulationDomain, out _));
			Assert.IsFalse(universe.IsCanonicalRegistered(foreign));
			Assert.IsFalse(universe.IsCanonicalAlive(stale));
			Assert.IsFalse(universe.TryDespawnCanonical(stale));
			Assert.IsFalse(universe.TryAttachDomain(stale, SimulationDomain));
			Assert.IsFalse(universe.TryDetachDomain(stale, SimulationDomain));

			// A valid canonical entity with no membership in the queried
			// domain fails with false.
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			Assert.IsFalse(universe.HasMembership(entity, PresentationDomain));
			Assert.IsFalse(universe.TryResolveLive(entity, PresentationDomain, out _));
			Assert.IsFalse(universe.TryDetachDomain(entity, PresentationDomain));
		}

		// ------------------------------------------------------------------
		// Adversarial: ownership conflict rejection.
		// ------------------------------------------------------------------

		[Test]
		public void ComponentOwnership_ConflictsRejected_SpawnOverridesValidated()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			Assert.IsTrue(universe.TryRegisterComponentOwnership(
				typeof(UniverseSimHealth), SimulationDomain));
			Assert.IsTrue(universe.TryRegisterComponentOwnership(
				typeof(UniverseSimHealth), SimulationDomain),
				"Re-registering the same owner is idempotent");
			Assert.IsFalse(universe.TryRegisterComponentOwnership(
				typeof(UniverseSimHealth), PresentationDomain),
				"A conflicting ownership claim is rejected");

			Assert.IsTrue(universe.TryGetComponentOwner(typeof(UniverseSimHealth), out var owner));
			Assert.AreEqual(SimulationDomain, owner);
			Assert.IsFalse(universe.TryGetComponentOwner(typeof(UniverseChurnB), out _));

			// A spawn override owned by another domain is rejected.
			Assert.IsTrue(universe.TryRegisterComponentOwnership(
				typeof(UniverseRenderMesh), PresentationDomain));
			Assert.IsFalse(universe.TrySpawnCanonical(
				new SpawnRequest().WithOverride(
					ComponentOverride.Create(new UniverseRenderMesh { Slot = 1 })),
				SimulationDomain, out _, out var conflictError));
			Assert.AreEqual(ESpawnStage.VALIDATION, conflictError.FailedStage);
			Assert.IsTrue(conflictError.Reason.Contains("UniverseRenderMesh"), conflictError.Reason);

			// The owned type spawns fine under its owning domain.
			Assert.IsTrue(universe.TrySpawnCanonical(
				new SpawnRequest().WithOverride(
					ComponentOverride.Create(new UniverseSimHealth { Value = 7 })),
				SimulationDomain, out var owned, out _));
			universe.TryResolveLive(owned, SimulationDomain, out var ownedDescriptor);
			Assert.IsTrue(ComponentsOf(ownedDescriptor).TryGetComponent<UniverseSimHealth>(out var health));
			Assert.AreEqual(7, health.Value);
		}

		// ------------------------------------------------------------------
		// Adversarial: the corrected WorldBridge integrated as the projection
		// primitive — the universe coordinates, the bridge copies.
		// ------------------------------------------------------------------

		[Test]
		public void WorldBridgeProjection_FollowsUniverseAuthorityLifecycle()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			var bridge = new WorldBridge(simulation, presentation,
				new[] { typeof(UniverseRenderTransform) });

			Assert.IsTrue(universe.TrySpawnCanonical(
				new SpawnRequest(), SimulationDomain, out var entity, out _));
			universe.TryResolveLive(entity, SimulationDomain, out var authority);
			Assert.IsTrue(ComponentsOf(authority)
				.TryAddComponent(new UniverseRenderTransform { X = 1, Y = 2, Z = 3 }));

			bridge.Sync();

			Assert.IsTrue(bridge.TryGetProjection(authority.Ref, out var projectionRef));
			Assert.IsTrue(presentation.HasEntity(projectionRef));
			Assert.IsTrue(presentation.TryGetEntity(projectionRef, out var projection));
			Assert.IsTrue(ComponentsOf(projection).TryGetComponent<UniverseRenderTransform>(out var rendered));
			Assert.AreEqual(1, rendered.X);
			Assert.AreEqual(2, rendered.Y);
			Assert.AreEqual(3, rendered.Z);

			// Authority despawn through the universe: the bridge's cleanup pass
			// removes the projection and its mapping.
			Assert.IsTrue(universe.TryDespawnCanonical(entity));
			bridge.Sync();

			Assert.IsFalse(presentation.HasEntity(projectionRef),
				"The projection is cleaned after the authority despawns");
			Assert.AreEqual(0, bridge.Projections.Count);
			Assert.IsFalse(bridge.TryGetProjection(authority.Ref, out _));
		}

		// ------------------------------------------------------------------
		// Adversarial: foreign universe references and universe-id validation.
		// ------------------------------------------------------------------

		[Test]
		public void ForeignUniverseReference_NeverResolves()
		{
			using var simulationOne = new ArchECSEntityManager(worldId: 0);
			using var simulationTwo = new ArchECSEntityManager(worldId: 3);
			using var universeOne = new EntityUniverse(1);
			using var universeTwo = new EntityUniverse(2);
			universeOne.TryRegisterDomain(SimulationDomain, simulationOne);
			universeTwo.TryRegisterDomain(SimulationDomain, simulationTwo);

			universeOne.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var inOne, out _);
			universeTwo.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var inTwo, out _);

			Assert.AreEqual(inOne.Id, inTwo.Id, "The numeric slots collide across universes");
			Assert.AreEqual(inOne.Generation, inTwo.Generation);
			Assert.AreNotEqual(inOne.UniverseId, inTwo.UniverseId);

			Assert.IsFalse(universeOne.TryResolveLive(inTwo, SimulationDomain, out _),
				"A reference from another universe never resolves here");
			Assert.IsFalse(universeTwo.TryResolveLive(inOne, SimulationDomain, out _));
			Assert.IsFalse(universeOne.HasMembership(inTwo, SimulationDomain));
			Assert.IsFalse(universeOne.IsCanonicalRegistered(inTwo));
			Assert.IsFalse(universeOne.TryDespawnCanonical(inTwo));

			Assert.IsTrue(universeOne.IsCanonicalAlive(inOne));
			Assert.IsTrue(universeTwo.IsCanonicalAlive(inTwo));

			Assert.Throws<ArgumentException>(() => new EntityUniverse(0));
			Assert.Throws<ArgumentException>(() => new EntityUniverse(-3));
		}

		// ------------------------------------------------------------------
		// Adversarial: primary detach is rejected — no authority-less entity.
		// ------------------------------------------------------------------

		[Test]
		public void PrimaryDetach_Rejected_NeverAuthorityLess()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			Assert.IsFalse(universe.TryDetachDomain(entity, SimulationDomain),
				"The primary membership is never detached in isolation");
			Assert.IsTrue(universe.HasMembership(entity, SimulationDomain));
			Assert.IsTrue(universe.IsCanonicalAlive(entity));
		}

		// ------------------------------------------------------------------
		// Adversarial: programmer-contract violations throw; disposed universe
		// fails honestly.
		// ------------------------------------------------------------------

		[Test]
		public void ProgrammerErrors_Throw_DisposedUniverseFailsHonestly()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);

			Assert.Throws<ArgumentNullException>(
				() => universe.TryRegisterDomain(SimulationDomain, null));
			Assert.Throws<ArgumentNullException>(
				() => universe.TryRegisterComponentOwnership(null, SimulationDomain));
			Assert.Throws<ArgumentNullException>(
				() => universe.TrySpawnCanonical(null, SimulationDomain, out _, out _));
			Assert.Throws<InvalidOperationException>(
				() => universe.TrySpawnCanonical(new SpawnRequest(), 999, out _, out _));
			Assert.Throws<InvalidOperationException>(
				() => universe.TryResolveLive(UniverseEntityRef.None, 999, out _));
			Assert.Throws<InvalidOperationException>(
				() => universe.TryAttachDomain(UniverseEntityRef.None, 999));
			Assert.Throws<InvalidOperationException>(
				() => universe.TryDetachDomain(UniverseEntityRef.None, 999));
			Assert.Throws<InvalidOperationException>(
				() => universe.TryGetMembership(UniverseEntityRef.None, 999, out _));
			Assert.Throws<InvalidOperationException>(
				() => universe.HasMembership(UniverseEntityRef.None, 999));
			Assert.Throws<InvalidOperationException>(
				() => universe.TryRegisterComponentOwnership(typeof(UniverseChurnA), 999));

			Assert.IsTrue(universe.TryRegisterDomain(SimulationDomain, simulation));
			Assert.IsTrue(universe.TryRegisterDomain(SimulationDomain, simulation),
				"Re-registering the same manager is idempotent");
			Assert.IsTrue(universe.TryRegisterDomain(PresentationDomain, presentation));
			Assert.IsFalse(universe.TryRegisterDomain(SimulationDomain, presentation),
				"A domain id mapped to a different manager is rejected");

			universe.Dispose();
			universe.Dispose();

			Assert.IsFalse(universe.IsCanonicalRegistered(new UniverseEntityRef(0, 0, ProofUniverseId)));
			Assert.IsFalse(universe.IsCanonicalAlive(new UniverseEntityRef(0, 0, ProofUniverseId)));
			Assert.IsFalse(universe.HasMembership(new UniverseEntityRef(0, 0, ProofUniverseId), SimulationDomain));
			Assert.IsFalse(universe.TryResolveLive(new UniverseEntityRef(0, 0, ProofUniverseId), SimulationDomain, out _));
			Assert.IsFalse(universe.TrySpawnCanonical(
				new SpawnRequest(), SimulationDomain, out var afterDispose, out var disposeError));
			Assert.IsFalse(afterDispose.IsValid);
			Assert.AreEqual(ESpawnStage.VALIDATION, disposeError.FailedStage);
			Assert.IsTrue(disposeError.Reason.Contains("disposed"), disposeError.Reason);
		}
	}
}