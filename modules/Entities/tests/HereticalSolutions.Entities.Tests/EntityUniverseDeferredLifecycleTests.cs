using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Deferred attach/detach lifecycle proofs for the entity universe:
	/// reserved operation tokens, the token-rejection seam against delayed or
	/// duplicate completions, failure compensation, the membership-state
	/// vocabulary, repeated attach/detach cycles across recycled generations,
	/// and honest registration behavior after disposal.
	/// </summary>
	public class EntityUniverseDeferredLifecycleTests
	{
		private const int SimulationDomain = 1;

		private const int PresentationDomain = 2;

		private const int ProofUniverseId = 1;

		// ------------------------------------------------------------------
		// Deferred attach: token reservation, completion, idempotency, and
		// token rejection.
		// ------------------------------------------------------------------

		[Test]
		public void DeferredAttach_CompletesWithReservedToken()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			Assert.IsTrue(universe.TrySpawnCanonical(
				new SpawnRequest(), SimulationDomain, out var entity, out _));

			Assert.IsTrue(universe.TryBeginDeferredAttach(entity, PresentationDomain, out var token));

			// The begin commits a Creating membership carrying the reserved
			// token; no domain entity exists yet and the membership does not
			// resolve.
			Assert.IsTrue(universe.TryGetMembership(entity, PresentationDomain, out var creating));
			Assert.AreEqual(EDomainMembershipState.CREATING, creating.State);
			Assert.AreEqual(token, creating.OperationToken);
			Assert.AreEqual(EntityRef.None, creating.DomainRef);
			Assert.IsFalse(universe.HasMembership(entity, PresentationDomain));
			Assert.IsFalse(universe.TryResolveLive(entity, PresentationDomain, out _));
			Assert.AreEqual(0, presentation.AllEntities.Count());

			Assert.IsTrue(universe.TryCompleteDeferredAttach(entity, PresentationDomain, token));

			Assert.IsTrue(universe.TryGetMembership(entity, PresentationDomain, out var active));
			Assert.AreEqual(EDomainMembershipState.ACTIVE, active.State);
			Assert.AreEqual(token, active.OperationToken);
			Assert.IsTrue(active.DomainRef.IsValid);
			Assert.IsTrue(universe.HasMembership(entity, PresentationDomain));
			Assert.IsTrue(universe.TryResolveLive(entity, PresentationDomain, out _));
			Assert.AreEqual(1, presentation.AllEntities.Count());
			Assert.IsTrue(universe.IsCanonicalAlive(entity));
		}

		[Test]
		public void DeferredAttach_DuplicateCompletion_IsIdempotentWithoutSecondDomainEntity()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryBeginDeferredAttach(entity, PresentationDomain, out var token);

			Assert.IsTrue(universe.TryCompleteDeferredAttach(entity, PresentationDomain, token));
			universe.TryGetMembership(entity, PresentationDomain, out var first);

			// A duplicate completion carrying the current token is an
			// idempotent success: no second domain entity, same membership.
			Assert.IsTrue(universe.TryCompleteDeferredAttach(entity, PresentationDomain, token));

			universe.TryGetMembership(entity, PresentationDomain, out var second);
			Assert.AreEqual(first.DomainRef, second.DomainRef);
			Assert.AreEqual(first.OperationToken, second.OperationToken);
			Assert.AreEqual(EDomainMembershipState.ACTIVE, second.State);
			Assert.AreEqual(1, presentation.AllEntities.Count());
		}

		[Test]
		public void DeferredAttach_StaleCompletion_CannotAffectNewerMembership()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			// Begin the deferred attach (token T1), retire the Creating
			// membership with the synchronous detach, then attach again (T2).
			Assert.IsTrue(universe.TryBeginDeferredAttach(entity, PresentationDomain, out var firstToken));
			Assert.IsTrue(universe.TryDetachDomain(entity, PresentationDomain));
			Assert.IsTrue(universe.TryAttachDomain(entity, PresentationDomain));
			universe.TryGetMembership(entity, PresentationDomain, out var newer);
			Assert.Greater(newer.OperationToken, firstToken);

			// The delayed completion carrying the stale token is rejected and
			// cannot touch the newer membership.
			Assert.IsFalse(universe.TryCompleteDeferredAttach(entity, PresentationDomain, firstToken));

			universe.TryGetMembership(entity, PresentationDomain, out var afterStale);
			Assert.AreEqual(newer.OperationToken, afterStale.OperationToken);
			Assert.AreEqual(EDomainMembershipState.ACTIVE, afterStale.State);
			Assert.AreEqual(newer.DomainRef, afterStale.DomainRef);
			Assert.AreEqual(1, presentation.AllEntities.Count());
			Assert.IsTrue(universe.TryResolveLive(entity, PresentationDomain, out _));
		}

		[Test]
		public void DeferredAttach_StaleCompletionAfterCanonicalSlotRecycle_IsRejected()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var original, out _);
			Assert.IsTrue(universe.TryBeginDeferredAttach(original, PresentationDomain, out var token));

			// Retire the canonical entity and recycle its slot.
			Assert.IsTrue(universe.TryDespawnCanonical(original));
			Assert.IsTrue(universe.TrySpawnCanonical(
				new SpawnRequest(), SimulationDomain, out var replacement, out _));
			Assert.AreEqual(original.Id, replacement.Id);
			Assert.AreEqual(original.Generation + 1, replacement.Generation);

			// The token-carrying completion for the retired reference is
			// rejected and never touches the recycled replacement.
			Assert.IsFalse(universe.TryCompleteDeferredAttach(original, PresentationDomain, token));
			Assert.IsFalse(universe.IsCanonicalRegistered(original));
			Assert.IsTrue(universe.IsCanonicalAlive(replacement));
			Assert.IsFalse(universe.HasMembership(replacement, PresentationDomain));
			Assert.AreEqual(0, presentation.AllEntities.Count());
		}

		[Test]
		public void DeferredAttach_UnknownToken_IsRejectedWithoutDisturbingThePendingMembership()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryBeginDeferredAttach(entity, PresentationDomain, out var token);

			Assert.IsFalse(universe.TryCompleteDeferredAttach(entity, PresentationDomain, token + 7));

			universe.TryGetMembership(entity, PresentationDomain, out var pending);
			Assert.AreEqual(EDomainMembershipState.CREATING, pending.State);

			Assert.IsTrue(universe.TryCompleteDeferredAttach(entity, PresentationDomain, token));
		}

		[Test]
		public void DeferredAttach_FailedDomainSpawn_CompensatesNoPartialMembership()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryBeginDeferredAttach(entity, PresentationDomain, out var token);

			presentation.Dispose();

			Assert.IsFalse(universe.TryCompleteDeferredAttach(entity, PresentationDomain, token));
			Assert.IsFalse(universe.HasMembership(entity, PresentationDomain));
			Assert.IsFalse(universe.TryGetMembership(entity, PresentationDomain, out _));
			Assert.IsTrue(universe.IsCanonicalAlive(entity));
			Assert.IsTrue(universe.TryResolveLive(entity, SimulationDomain, out _));
		}

		[Test]
		public void DeferredAttach_Begin_RejectsExistingAndInProgressMemberships()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			// An existing Active membership rejects a deferred begin.
			universe.TryAttachDomain(entity, PresentationDomain);
			Assert.IsFalse(universe.TryBeginDeferredAttach(entity, PresentationDomain, out _));

			// A second begin against an in-progress Creating membership is
			// rejected.
			using var second = new ArchECS.ArchECSEntityManager(worldId: 2);
			Assert.IsTrue(universe.TryRegisterDomain(3, second));
			Assert.IsTrue(universe.TryBeginDeferredAttach(entity, 3, out _));
			Assert.IsFalse(universe.TryBeginDeferredAttach(entity, 3, out _));
		}

		[Test]
		public void DeferredAttach_Begin_RejectsDeadStaleAndForeignReferences()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			Assert.IsTrue(universe.TryDespawnCanonical(entity));

			// Retired reference.
			Assert.IsFalse(universe.TryBeginDeferredAttach(entity, PresentationDomain, out _));

			// Foreign universe reference over a live slot shape.
			var foreign = new UniverseEntityRef(entity.Id, entity.Generation, ProofUniverseId + 50);
			Assert.IsFalse(universe.TryBeginDeferredAttach(foreign, PresentationDomain, out _));

			// Unknown domain is a programmer error.
			Assert.Throws<System.InvalidOperationException>(
				() => universe.TryBeginDeferredAttach(entity, 999, out _));
		}

		// ------------------------------------------------------------------
		// Deferred detach: retirement, idempotent rejection, token protection,
		// and the defined failure state.
		// ------------------------------------------------------------------

		[Test]
		public void DeferredDetach_RetiresMembershipAndKeepsCanonicalAlive()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);
			universe.TryGetMembership(entity, PresentationDomain, out var attached);

			Assert.IsTrue(universe.TryBeginDeferredDetach(entity, PresentationDomain));

			// Detaching: the membership stops resolving but the domain entity
			// still exists until the deferred completion.
			universe.TryGetMembership(entity, PresentationDomain, out var detaching);
			Assert.AreEqual(EDomainMembershipState.DETACHING, detaching.State);
			Assert.AreEqual(attached.OperationToken, detaching.OperationToken);
			Assert.IsFalse(universe.HasMembership(entity, PresentationDomain));
			Assert.IsFalse(universe.TryResolveLive(entity, PresentationDomain, out _));
			Assert.AreEqual(1, presentation.AllEntities.Count());

			Assert.IsTrue(universe.TryCompleteDeferredDetach(entity, PresentationDomain, attached.OperationToken));

			Assert.IsFalse(universe.TryGetMembership(entity, PresentationDomain, out _));
			Assert.AreEqual(0, presentation.AllEntities.Count());
			Assert.IsTrue(universe.IsCanonicalAlive(entity));
			Assert.IsTrue(universe.TryResolveLive(entity, SimulationDomain, out _));
		}

		[Test]
		public void DeferredDetach_DuplicateCompletion_IsRejectedWithoutSecondDestruction()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);
			universe.TryGetMembership(entity, PresentationDomain, out var attached);
			universe.TryBeginDeferredDetach(entity, PresentationDomain);

			Assert.IsTrue(universe.TryCompleteDeferredDetach(entity, PresentationDomain, attached.OperationToken));

			// The detach completion is single-shot: the retired membership
			// rejects the duplicate, and a fresh attach still works.
			Assert.IsFalse(universe.TryCompleteDeferredDetach(entity, PresentationDomain, attached.OperationToken));
			Assert.IsTrue(universe.TryAttachDomain(entity, PresentationDomain));
			universe.TryGetMembership(entity, PresentationDomain, out var reattached);
			Assert.Greater(reattached.OperationToken, attached.OperationToken);
		}

		[Test]
		public void DeferredDetach_StaleCompletionAfterReattach_CannotTouchNewMembership()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);
			universe.TryGetMembership(entity, PresentationDomain, out var first);
			universe.TryBeginDeferredDetach(entity, PresentationDomain);
			universe.TryCompleteDeferredDetach(entity, PresentationDomain, first.OperationToken);

			// Re-attach under a newer token, then deliver the stale detach
			// completion: it must not destroy the newer membership.
			universe.TryAttachDomain(entity, PresentationDomain);
			universe.TryGetMembership(entity, PresentationDomain, out var newer);
			Assert.Greater(newer.OperationToken, first.OperationToken);

			Assert.IsFalse(universe.TryCompleteDeferredDetach(entity, PresentationDomain, first.OperationToken));

			universe.TryGetMembership(entity, PresentationDomain, out var afterStale);
			Assert.AreEqual(newer.OperationToken, afterStale.OperationToken);
			Assert.AreEqual(EDomainMembershipState.ACTIVE, afterStale.State);
			Assert.IsTrue(presentation.HasEntity(newer.DomainRef));
			Assert.IsTrue(universe.TryResolveLive(entity, PresentationDomain, out _));
		}

		[Test]
		public void DeferredDetach_FailedDomainDespawn_LeavesDefinedDetachingState()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);
			universe.TryGetMembership(entity, PresentationDomain, out var attached);
			universe.TryBeginDeferredDetach(entity, PresentationDomain);

			presentation.Dispose();

			// The completion fails honestly and the membership stays Detaching
			// — a defined state: it no longer resolves, and the canonical
			// despawn still retires it.
			Assert.IsFalse(universe.TryCompleteDeferredDetach(entity, PresentationDomain, attached.OperationToken));
			universe.TryGetMembership(entity, PresentationDomain, out var detaching);
			Assert.AreEqual(EDomainMembershipState.DETACHING, detaching.State);
			Assert.IsFalse(universe.HasMembership(entity, PresentationDomain));
			Assert.IsTrue(universe.IsCanonicalAlive(entity));

			Assert.IsTrue(universe.TryDespawnCanonical(entity));
			Assert.IsFalse(universe.IsCanonicalRegistered(entity));
		}

		[Test]
		public void DeferredDetach_PrimaryMembership_IsRejected()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			Assert.IsFalse(universe.TryBeginDeferredDetach(entity, SimulationDomain));
			Assert.IsFalse(universe.TryCompleteDeferredDetach(entity, SimulationDomain, 0));
			Assert.IsTrue(universe.IsCanonicalAlive(entity));
		}

		[Test]
		public void DeferredDetach_Begin_RequiresAnActiveSecondaryMembership()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			// A Creating membership cannot begin a deferred detach.
			universe.TryBeginDeferredAttach(entity, PresentationDomain, out _);
			Assert.IsFalse(universe.TryBeginDeferredDetach(entity, PresentationDomain));

			// Complete the attach, begin a deferred detach, and confirm an
			// in-progress detach is not begun again.
			universe.TryGetMembership(entity, PresentationDomain, out var creating);
			universe.TryCompleteDeferredAttach(entity, PresentationDomain, creating.OperationToken);
			universe.TryGetMembership(entity, PresentationDomain, out var attached);
			universe.TryBeginDeferredDetach(entity, PresentationDomain);
			Assert.IsFalse(universe.TryBeginDeferredDetach(entity, PresentationDomain));
		}

		[Test]
		public void SyncDetach_OnCreatingMembership_RetiresWithoutDomainEntity()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryBeginDeferredAttach(entity, PresentationDomain, out var firstToken);
			Assert.AreEqual(0, presentation.AllEntities.Count());

			// The synchronous detach retires the Creating membership without
			// any domain entity ever existing.
			Assert.IsTrue(universe.TryDetachDomain(entity, PresentationDomain));
			Assert.IsFalse(universe.TryGetMembership(entity, PresentationDomain, out _));
			Assert.AreEqual(0, presentation.AllEntities.Count());

			// A fresh attach works under a newer token.
			Assert.IsTrue(universe.TryAttachDomain(entity, PresentationDomain));
			universe.TryGetMembership(entity, PresentationDomain, out var attached);
			Assert.Greater(attached.OperationToken, firstToken);
			Assert.IsTrue(universe.TryResolveLive(entity, PresentationDomain, out _));
		}

		// ------------------------------------------------------------------
		// Repeated cycles and recycled generations.
		// ------------------------------------------------------------------

		[Test]
		public void AttachDetach_Cycles_AdvanceTokensAndNeverResolveRetiredDomainRefs()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			long previousToken = -1;
			var previousDomainRef = EntityRef.None;

			for (int cycle = 0; cycle < 3; cycle++)
			{
				Assert.IsTrue(universe.TryAttachDomain(entity, PresentationDomain));
				universe.TryGetMembership(entity, PresentationDomain, out var membership);
				Assert.Greater(membership.OperationToken, previousToken);
				Assert.AreNotEqual(previousDomainRef, membership.DomainRef);
				Assert.IsTrue(universe.TryResolveLive(entity, PresentationDomain, out _));

				Assert.IsTrue(universe.TryDetachDomain(entity, PresentationDomain));
				Assert.IsFalse(universe.HasMembership(entity, PresentationDomain));

				previousToken = membership.OperationToken;
				previousDomainRef = membership.DomainRef;
			}

			// The last retired domain reference never resolves again.
			Assert.IsFalse(presentation.HasEntity(previousDomainRef));

			// A final attach still works after the cycles.
			Assert.IsTrue(universe.TryAttachDomain(entity, PresentationDomain));
			Assert.IsTrue(universe.IsCanonicalAlive(entity));
		}

		[Test]
		public void CanonicalRecycle_AttachDetachInNewGeneration_WorksWithoutResurrectingTheOldRef()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var original, out _);
			universe.TryAttachDomain(original, PresentationDomain);
			Assert.IsTrue(universe.TryDespawnCanonical(original));

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var replacement, out _);
			Assert.AreEqual(original.Id, replacement.Id);
			Assert.AreEqual(original.Generation + 1, replacement.Generation);

			// The old reference is dead everywhere; the recycled replacement
			// attaches and resolves independently.
			Assert.IsFalse(universe.IsCanonicalRegistered(original));
			Assert.IsFalse(universe.HasMembership(original, PresentationDomain));
			Assert.IsFalse(universe.TryResolveLive(original, PresentationDomain, out _));
			Assert.IsTrue(universe.TryAttachDomain(replacement, PresentationDomain));
			Assert.IsTrue(universe.TryResolveLive(replacement, PresentationDomain, out _));
			Assert.IsTrue(universe.IsCanonicalAlive(replacement));
		}

		// ------------------------------------------------------------------
		// Registration honesty after disposal and the state vocabulary.
		// ------------------------------------------------------------------

		[Test]
		public void RegistrationAfterDispose_FailsHonestly()
		{
			var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);
			universe.TryRegisterComponentOwnership(typeof(UniverseSimHealth), SimulationDomain);
			universe.TryRegisterProjectedComponent(
				typeof(UniverseSimHealth), SimulationDomain, PresentationDomain);
			var bridge = new WorldBridge(
				simulation, presentation, new[] { typeof(UniverseRenderTransform) });
			universe.TryRegisterProjection(bridge, SimulationDomain);

			universe.Dispose();

			Assert.IsFalse(universe.TryRegisterDomain(3, simulation));
			Assert.IsFalse(universe.TryRegisterComponentOwnership(typeof(UniverseChurnA), SimulationDomain));
			Assert.IsFalse(universe.TryGetComponentOwner(typeof(UniverseSimHealth), out _));
			Assert.IsFalse(universe.TryRegisterProjectedComponent(
				typeof(UniverseChurnA), SimulationDomain, PresentationDomain));
			Assert.IsFalse(universe.TryRegisterProjection(bridge, SimulationDomain));

			simulation.Dispose();
			presentation.Dispose();
		}

		[Test]
		public void MembershipStateVocabulary_TransientStatesAreOnlyObservableThroughTheDeferredProtocols()
		{
			using var simulation = new ArchECS.ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECS.ArchECSEntityManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			// The synchronous protocols commit atomically: Active is observed
			// directly and the retirement removes the record — the transient
			// states are never externally observable there.
			universe.TryAttachDomain(entity, PresentationDomain);
			universe.TryGetMembership(entity, PresentationDomain, out var attached);
			Assert.AreEqual(EDomainMembershipState.ACTIVE, attached.State);
			universe.TryDetachDomain(entity, PresentationDomain);
			Assert.IsFalse(universe.TryGetMembership(entity, PresentationDomain, out _));

			// The deferred protocols expose the transient states.
			universe.TryBeginDeferredAttach(entity, PresentationDomain, out _);
			universe.TryGetMembership(entity, PresentationDomain, out var creating);
			Assert.AreEqual(EDomainMembershipState.CREATING, creating.State);

			universe.TryCompleteDeferredAttach(entity, PresentationDomain, creating.OperationToken);
			universe.TryBeginDeferredDetach(entity, PresentationDomain);
			universe.TryGetMembership(entity, PresentationDomain, out var detaching);
			Assert.AreEqual(EDomainMembershipState.DETACHING, detaching.State);

			// Retirement removes the membership record: the Destroyed
			// vocabulary state is never observed by an external query.
			Assert.IsTrue(universe.TryCompleteDeferredDetach(entity, PresentationDomain, detaching.OperationToken));
			Assert.IsTrue(universe.TryDespawnCanonical(entity));
			Assert.IsFalse(universe.TryGetMembership(entity, PresentationDomain, out _));
			Assert.IsTrue(System.Enum.IsDefined(
				typeof(EDomainMembershipState), EDomainMembershipState.DESTROYED));
		}
	}
}