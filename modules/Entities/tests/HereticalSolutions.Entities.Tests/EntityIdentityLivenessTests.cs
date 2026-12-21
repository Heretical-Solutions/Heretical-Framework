using System;
using System.Collections.Generic;

using NUnit.Framework;

using Arch.Core;

using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Snapshots;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Entity identity and liveness contract (IL1–IL18): world qualification of
	/// reference queries, truthful liveness (registered vs live), registration
	/// queries, reconciliation after direct native destruction, pre-allocated
	/// slot claiming, preallocation identity invariants under pressure, stasis
	/// reference validation, enumeration consistency, invalid/default
	/// references, and the defined behaviour of a post-spawn handler failure.
	/// </summary>
	public class EntityIdentityLivenessTests
	{
		private struct ProbeTag
		{
			public int Value;
		}

		private static FakeNativeEntity KillNative(FakeEntityManager manager, EntityRef entityRef)
		{
			Assert.IsTrue(manager.TryGetEntity(entityRef, out var descriptor));

			var native = (FakeNativeEntity)descriptor.EntityObject;
			native.Alive = false;

			return native;
		}

		private static int CountLive(FakeEntityManager manager)
		{
			int count = 0;

			foreach (var entityRef in manager.AllRefs)
			{
				if (manager.HasEntity(entityRef))
					count++;
			}

			return count;
		}

		private static int CountRegistered(FakeEntityManager manager)
		{
			int count = 0;

			foreach (var entityRef in manager.AllRefs)
			{
				if (manager.IsRegistered(entityRef))
					count++;
			}

			return count;
		}

		[Test]
		public void IL1_ForeignWorldRef_CollidingIdentityRejectedEverywhere()
		{
			using var manager = new FakeEntityManager(worldId: 2);

			var live = manager.Spawn(new SpawnRequest());
			var foreign = new EntityRef(live.Id, live.Generation, 99);

			Assert.IsFalse(manager.HasEntity(foreign));
			Assert.IsFalse(manager.TryGetEntity(foreign, out var foreignDescriptor));
			Assert.IsNull(foreignDescriptor);
			Assert.IsFalse(manager.IsRegistered(foreign));
			Assert.IsFalse(manager.TryDespawn(foreign));
			Assert.IsFalse(manager.TryDespawnToStasis(foreign));
			Assert.IsFalse(manager.TryRespawn(foreign, out _, out _));

			Assert.IsFalse(manager.TrySpawn(
				new SpawnRequest().WithCloneSource(foreign), out _, out var error));
			Assert.AreEqual(ESpawnStage.VALIDATION, error.FailedStage);

			Assert.IsFalse(manager.TrySpawn(
				new SpawnRequest().WithPreAllocatedRef(foreign), out _, out error));
			Assert.AreEqual(ESpawnStage.VALIDATION, error.FailedStage);

			// The local entity is untouched by every rejected foreign query.
			Assert.IsTrue(manager.HasEntity(live));
			Assert.IsTrue(manager.IsRegistered(live));
			Assert.IsTrue(manager.TryGetEntity(live, out var local));
			Assert.IsTrue(local.IsAlive);
		}

		[Test]
		public void IL2_ForeignWorld_CrossManagerCollisionDoesNotResolve()
		{
			using var source = new FakeEntityManager(worldId: 5);
			using var target = new FakeEntityManager(worldId: 6);

			var sourceRef = source.Spawn(new SpawnRequest());

			// The target manager is empty and in another world: the foreign
			// reference resolves nowhere there.
			Assert.IsFalse(target.HasEntity(sourceRef));
			Assert.IsFalse(target.TryGetEntity(sourceRef, out _));
			Assert.IsFalse(target.IsRegistered(sourceRef));
			Assert.IsFalse(target.TryDespawn(sourceRef));

			var targetRef = target.Spawn(new SpawnRequest());

			Assert.IsFalse(target.HasEntity(sourceRef));
			Assert.IsTrue(target.HasEntity(targetRef));
			Assert.IsTrue(source.HasEntity(sourceRef));
			Assert.IsFalse(source.HasEntity(targetRef));

			// Each manager resolves its own slot 0 generation 0 through the
			// world-agnostic sentinel, locally.
			Assert.IsTrue(source.HasEntity(new EntityRef(0, 0, -1)));
			Assert.IsTrue(target.HasEntity(new EntityRef(0, 0, -1)));
		}

		[Test]
		public void IL3_NegativeNonSentinelWorld_Rejected()
		{
			using var manager = new FakeEntityManager(worldId: 0);

			var live = manager.Spawn(new SpawnRequest());

			// Only -1 is the world-agnostic sentinel; any other world id —
			// including other negative values — is foreign.
			var foreign = new EntityRef(live.Id, live.Generation, -5);

			Assert.IsFalse(manager.HasEntity(foreign));
			Assert.IsFalse(manager.TryGetEntity(foreign, out _));
			Assert.IsFalse(manager.IsRegistered(foreign));
			Assert.IsFalse(manager.TryDespawn(foreign));

			Assert.IsTrue(manager.HasEntity(live));
		}

		[Test]
		public void IL4_WorldAgnosticMinusOne_ResolvesLocally_PerOperation()
		{
			using var manager = new FakeEntityManager(worldId: 3);

			var live = manager.Spawn(new SpawnRequest());
			var agnostic = new EntityRef(live.Id, live.Generation, -1);

			// Read queries: the world-agnostic reference resolves against this
			// manager's own registry.
			Assert.IsTrue(manager.HasEntity(agnostic));
			Assert.IsTrue(manager.TryGetEntity(agnostic, out var descriptor));
			Assert.AreEqual(live, descriptor.Ref);
			Assert.IsTrue(manager.IsRegistered(agnostic));

			// Mutation: despawn through the world-agnostic reference recycles
			// the slot; the manager-world reference then goes stale with it.
			Assert.IsTrue(manager.TryDespawn(agnostic));
			Assert.IsFalse(manager.HasEntity(live));
			Assert.IsFalse(manager.IsRegistered(live));
			Assert.IsFalse(manager.HasEntity(agnostic));
		}

		[Test]
		public void IL5_StaleGeneration_AfterSlotReuse_AllQueriesHonest()
		{
			using var manager = new FakeEntityManager();

			var first = manager.Spawn(new SpawnRequest());
			Assert.IsTrue(manager.TryDespawn(first));

			var second = manager.Spawn(new SpawnRequest());
			Assert.AreEqual(first.Id, second.Id, "Slot should be recycled");
			Assert.AreNotEqual(first.Generation, second.Generation);

			Assert.IsFalse(manager.HasEntity(first));
			Assert.IsFalse(manager.TryGetEntity(first, out _));
			Assert.IsFalse(manager.IsRegistered(first));
			Assert.IsFalse(manager.TryDespawn(first));
			Assert.IsFalse(manager.TryDespawnToStasis(first));
			Assert.IsFalse(manager.TrySpawn(
				new SpawnRequest().WithCloneSource(first), out _, out _));

			Assert.IsTrue(manager.IsRegistered(second));
			Assert.IsTrue(manager.HasEntity(second));
			Assert.IsTrue(manager.TryGetEntityById(first.Id, out var byId));
			Assert.AreEqual(second, byId.Ref);
		}

		[Test]
		public void IL6_NativeDestruction_RegistrationSurvives_LivenessTruthful()
		{
			using var manager = new FakeEntityManager();

			var live = manager.Spawn(new SpawnRequest());
			var native = KillNative(manager, live);

			// The corrected contract: a registered-but-natively-destroyed
			// entity is not live.
			Assert.IsFalse(manager.HasEntity(live));
			Assert.IsFalse(manager.TryGetEntity(live, out var dead));
			Assert.IsNull(dead);

			// The registration record survives until reconciled — detectable.
			Assert.IsTrue(manager.IsRegistered(live));

			// Enumeration lists registrations, not liveness: the dead
			// registration is still enumerated and reports backend-truth.
			Assert.AreEqual(1, CountRegistered(manager));

			int enumerated = 0;
			foreach (var descriptor in manager.AllEntities)
			{
				enumerated++;
				Assert.IsFalse(descriptor.IsAlive);
			}

			Assert.AreEqual(1, enumerated);

			bool refEnumerated = false;
			foreach (var entityRef in manager.AllRefs)
			{
				if (entityRef == live)
					refEnumerated = true;
			}

			Assert.IsTrue(refEnumerated);

			// The generation-agnostic lookup is a registration lookup and is
			// unaffected by native liveness.
			Assert.IsTrue(manager.TryGetEntityById(live.Id, out var byId));
			Assert.IsFalse(byId.IsAlive);

			Assert.IsFalse(native.Alive);
		}

		[Test]
		public void IL7_CloneSource_WorldQualifiedAndLiveTruthful()
		{
			using var manager = new ArchECSEntityManager(worldId: 0);

			var source = manager.Spawn(new SpawnRequest());
			Assert.IsTrue(manager.TryGetEntity(source, out var sourceDescriptor));
			((IEntityWithComponents)sourceDescriptor).TryAddComponent(new ProbeTag { Value = 1 });

			// A world-agnostic clone reference resolves to the live source and
			// the clone carries its components.
			Assert.IsTrue(manager.TrySpawn(
				new SpawnRequest().WithCloneSource(new EntityRef(source.Id, source.Generation, -1)),
				out var agnosticClone, out _));
			Assert.IsTrue(((IEntityWithComponents)agnosticClone).TryGetComponent<ProbeTag>(out var tag));
			Assert.AreEqual(1, tag.Value);

			// Direct native destruction makes the source not live: cloning it
			// fails validation under the truthful "live entity" contract.
			manager.World.Destroy(((ArchECSEntityDescriptor)sourceDescriptor).Entity);

			Assert.IsFalse(manager.TrySpawn(
				new SpawnRequest().WithCloneSource(source), out _, out var error));
			Assert.AreEqual(ESpawnStage.VALIDATION, error.FailedStage);
			Assert.IsTrue(error.Reason.Contains("live"), error.Reason);

			// A foreign-world reference to a live local entity is not a clone
			// source here.
			var other = manager.Spawn(new SpawnRequest());

			Assert.IsFalse(manager.TrySpawn(
				new SpawnRequest().WithCloneSource(new EntityRef(other.Id, other.Generation, 42)),
				out _, out error));
			Assert.AreEqual(ESpawnStage.VALIDATION, error.FailedStage);
		}

		[Test]
		public void IL8_PreAllocatedRef_SlotClaimingRules()
		{
			using var manager = new FakeEntityManager(worldId: 7);

			// (a) A natively destroyed registration is not an in-use slot: the
			// pre-allocated claim takes it over and reconciles the stale record.
			var dead = manager.Spawn(new SpawnRequest());
			var oldNative = KillNative(manager, dead);

			Assert.IsTrue(manager.TrySpawn(
				new SpawnRequest().WithPreAllocatedRef(dead), out var reborn, out _));
			Assert.AreEqual(dead, reborn.Ref);
			Assert.IsTrue(reborn.IsAlive);
			Assert.AreNotSame(oldNative, reborn.EntityObject);
			Assert.IsTrue(((FakeNativeEntity)reborn.EntityObject).Alive);

			// (b) A live registration keeps its slot unavailable.
			var live = manager.Spawn(new SpawnRequest());

			Assert.IsFalse(manager.TrySpawn(
				new SpawnRequest().WithPreAllocatedRef(live), out _, out var error));
			Assert.AreEqual(ESpawnStage.VALIDATION, error.FailedStage);
			Assert.IsTrue(error.Reason.Contains("already in use"), error.Reason);
			Assert.IsTrue(manager.HasEntity(live));

			// (c) A world-agnostic pre-allocation is stamped with the
			// manager's own world.
			Assert.IsTrue(manager.TrySpawn(
				new SpawnRequest().WithPreAllocatedRef(new EntityRef(50, 3)),
				out var stamped, out _));
			Assert.AreEqual(7, stamped.Ref.WorldId);
			Assert.AreEqual(50, stamped.Ref.Id);
			Assert.AreEqual(3, stamped.Ref.Generation);

			// (d) A foreign-world pre-allocation is rejected.
			Assert.IsFalse(manager.TrySpawn(
				new SpawnRequest().WithPreAllocatedRef(new EntityRef(60, 0, 99)),
				out _, out error));
			Assert.AreEqual(ESpawnStage.VALIDATION, error.FailedStage);
			Assert.IsTrue(error.Reason.Contains("world"), error.Reason);
		}

		[Test]
		public void IL9_TryDespawn_AfterNativeDestruction_Reconciles()
		{
			using var manager = new FakeEntityManager();

			var live = manager.Spawn(new SpawnRequest());
			KillNative(manager, live);

			// Reconciliation: honest true, no crash, registration removed.
			Assert.IsTrue(manager.TryDespawn(live));
			Assert.IsFalse(manager.IsRegistered(live));
			Assert.IsFalse(manager.HasEntity(live));
			Assert.AreEqual(1, manager.DestroyedCount);
			Assert.AreEqual(0, CountRegistered(manager));

			// A second despawn of the reconciled reference fails.
			Assert.IsFalse(manager.TryDespawn(live));

			// The slot recycles with a bumped generation: the old reference
			// stays stale forever and a fresh spawn reuses the slot.
			var reborn = manager.Spawn(new SpawnRequest());
			Assert.AreEqual(live.Id, reborn.Id);
			Assert.AreEqual(live.Generation + 1, reborn.Generation);
			Assert.IsTrue(manager.HasEntity(reborn));
		}

		[Test]
		public void IL10_StasisDespawn_AfterNativeDestruction_RespawnsIdentity()
		{
			using var manager = new FakeEntityManager();

			var live = manager.Spawn(new SpawnRequest());
			KillNative(manager, live);

			// Stasis despawn reconciles the dead registration and keeps the
			// stored spawn request for respawn.
			Assert.IsTrue(manager.TryDespawnToStasis(live));
			Assert.IsFalse(manager.HasEntity(live));
			Assert.IsFalse(manager.IsRegistered(live));

			Assert.IsTrue(manager.TryRespawn(live, out var respawned, out _));
			Assert.AreEqual(live, respawned.Ref);
			Assert.IsTrue(respawned.IsAlive);
			Assert.IsTrue(manager.HasEntity(live));

			// The stasis record is consumed by the successful respawn.
			Assert.IsFalse(manager.TryRespawn(live, out _, out _));
		}

		[Test]
		public void IL11_SpawnDespawnRecyclePressure_IdentityInvariantsHold()
		{
			using var manager = new FakeEntityManager(worldId: 4);

			var s0 = manager.Spawn(new SpawnRequest());
			var s1 = manager.Spawn(new SpawnRequest());
			Assert.AreEqual(0, s0.Id);
			Assert.AreEqual(1, s1.Id);

			// Pre-allocating id 5 advances the fresh-allocation counter past
			// it: fresh spawns never hand out a registered pre-allocated id.
			var pre = manager.Spawn(
				new SpawnRequest().WithPreAllocatedRef(new EntityRef(5, 3)));
			Assert.AreEqual(5, pre.Id);
			Assert.AreEqual(3, pre.Generation);

			var s2 = manager.Spawn(new SpawnRequest());
			var s3 = manager.Spawn(new SpawnRequest());
			var s4 = manager.Spawn(new SpawnRequest());
			Assert.GreaterOrEqual(s2.Id, 6, "Fresh allocation resumes past the pre-allocated id");
			Assert.AreEqual(6, s2.Id);
			Assert.AreEqual(7, s3.Id);
			Assert.AreEqual(8, s4.Id);

			Assert.IsTrue(manager.TryDespawn(s0));
			Assert.IsTrue(manager.TryDespawn(pre));

			// Freed slots recycle with bumped generations; the stale references
			// stay rejected.
			var s6 = manager.Spawn(new SpawnRequest());
			var s7 = manager.Spawn(new SpawnRequest());
			Assert.AreEqual(5, s6.Id);
			Assert.AreEqual(4, s6.Generation);
			Assert.AreEqual(0, s7.Id);
			Assert.AreEqual(1, s7.Generation);

			Assert.IsFalse(manager.HasEntity(s0));
			Assert.IsFalse(manager.IsRegistered(s0));
			Assert.IsFalse(manager.HasEntity(pre));
			Assert.IsFalse(manager.IsRegistered(pre));
			Assert.IsTrue(manager.HasEntity(s6));
			Assert.IsTrue(manager.HasEntity(s7));

			// A natively destroyed registration is reconciled by despawn and
			// its slot recycles with a bumped generation.
			KillNative(manager, s1);
			Assert.IsTrue(manager.TryDespawn(s1));

			var s8 = manager.Spawn(new SpawnRequest());
			Assert.AreEqual(1, s8.Id);
			Assert.AreEqual(1, s8.Generation);
			Assert.IsFalse(manager.HasEntity(s1));

			// Enumeration consistency: the liveness-filtered registration count
			// equals the live-descriptor count, and live ids are unique.
			Assert.AreEqual(6, CountLive(manager));

			var liveIds = new List<long>();
			foreach (var descriptor in manager.AllEntities)
			{
				if (descriptor.IsAlive)
					liveIds.Add(descriptor.Ref.Id);
			}

			Assert.AreEqual(6, liveIds.Count);
			Assert.AreEqual(6, new HashSet<long>(liveIds).Count, "Live ids must be unique");
			Assert.AreEqual(CountRegistered(manager), 6);
		}

		[Test]
		public void IL12_LogicalNativeIdentity_IndependentSpaces_UnderPressure()
		{
			using var manager = new ArchECSEntityManager(worldId: 0);

			// Logical slot ids and backend native entity ids are independent
			// identity spaces: only the logical space carries the generation
			// (ABA) guarantee, and no invariant equates the two.
			var e0 = manager.Spawn(new SpawnRequest());
			var e1 = manager.Spawn(new SpawnRequest());
			var e2 = manager.Spawn(new SpawnRequest());

			Assert.IsTrue(manager.TryGetEntity(e1, out var firstDescriptor));
			var firstNative = ((ArchECSEntityDescriptor)firstDescriptor).Entity;

			Assert.IsTrue(manager.TryDespawn(e1));
			Assert.IsFalse(manager.World.IsAlive(firstNative));

			// The recycled logical slot gets a bumped generation and a fresh
			// native entity; whether the backend reuses the native id is
			// unobserved and never guaranteed.
			var e1b = manager.Spawn(new SpawnRequest());
			Assert.AreEqual(e1.Id, e1b.Id);
			Assert.AreEqual(e1.Generation + 1, e1b.Generation);
			Assert.IsTrue(manager.TryGetEntity(e1b, out var rebornDescriptor));
			var rebornNative = ((ArchECSEntityDescriptor)rebornDescriptor).Entity;
			Assert.IsTrue(manager.World.IsAlive(rebornNative));

			// A pre-allocated logical id is honoured in the logical space; the
			// native identity is whatever the backend assigned.
			var pre = manager.Spawn(
				new SpawnRequest().WithPreAllocatedRef(new EntityRef(100, 0)));
			Assert.AreEqual(100, pre.Id);
			Assert.IsTrue(manager.TryGetEntityById(100, out var preDescriptor));
			Assert.AreEqual(pre, preDescriptor.Ref);

			// Every live native entity in the world is distinct, while the
			// logical registry stays the sole source of reference identity.
			var liveNatives = new List<object>();
			foreach (var descriptor in manager.AllEntities)
			{
				Assert.IsTrue(descriptor.IsAlive);
				liveNatives.Add(descriptor.EntityObject);
			}

			Assert.AreEqual(4, liveNatives.Count);

			for (int i = 0; i < liveNatives.Count; i++)
			{
				for (int j = i + 1; j < liveNatives.Count; j++)
					Assert.IsFalse(
						liveNatives[i].Equals(liveNatives[j]),
						"Live native entities must be distinct");
			}
		}

		[Test]
		public void IL13_Snapshot_CaptureSkipsNativelyDead_RestoreRespawnsUnderOriginalRef()
		{
			using var manager = new ArchECSEntityManager(worldId: 0);
			var store = new SnapshotRingBuffer(manager, capacity: 8);

			var entity = manager.Spawn(new SpawnRequest());
			Assert.IsTrue(manager.TryGetEntity(entity, out var descriptor));
			((IEntityWithComponents)descriptor).TryAddComponent(new ProbeTag { Value = 7 });

			store.Capture(1);

			// Destroy directly through the world, bypassing the manager.
			manager.World.Destroy(((ArchECSEntityDescriptor)descriptor).Entity);

			// Capture reads live entities: the dead registration is skipped.
			store.Capture(2);
			Assert.IsTrue(store.TryGet(2, out var second));
			Assert.AreEqual(0, second.Entities.Length);

			// Restore respawns under the original ref: the pre-allocated claim
			// takes over the natively destroyed registration.
			Assert.IsTrue(store.Restore(1));
			Assert.IsTrue(manager.HasEntity(entity));
			Assert.IsTrue(manager.TryGetEntity(entity, out var restored));
			Assert.IsTrue(restored.IsAlive);

			var components = (IEntityWithComponents)restored;
			Assert.IsTrue(components.TryGetComponent<ProbeTag>(out var tag));
			Assert.AreEqual(7, tag.Value);
		}

		[Test]
		public void IL14_SnapshotRestore_ReconcilesGhostNotInSnapshot()
		{
			using var manager = new ArchECSEntityManager(worldId: 0);
			var store = new SnapshotRingBuffer(manager, capacity: 8);

			var e1 = manager.Spawn(new SpawnRequest());
			Assert.IsTrue(manager.TryGetEntity(e1, out var first));
			((IEntityWithComponents)first).TryAddComponent(new ProbeTag { Value = 3 });
			store.Capture(1);

			var e2 = manager.Spawn(new SpawnRequest());

			// E1 dies natively (ghost registration); E2 was never captured.
			manager.World.Destroy(((ArchECSEntityDescriptor)first).Entity);

			Assert.IsTrue(store.Restore(1));

			// E1 is respawned under its original ref with snapshot state; E2 —
			// registered now but absent from the snapshot — is despawned.
			Assert.IsTrue(manager.HasEntity(e1));
			Assert.IsTrue(manager.TryGetEntity(e1, out var restored));
			Assert.IsTrue(restored.IsAlive);

			var components = (IEntityWithComponents)restored;
			Assert.IsTrue(components.TryGetComponent<ProbeTag>(out var tag));
			Assert.AreEqual(3, tag.Value);

			Assert.IsFalse(manager.HasEntity(e2));
			Assert.IsFalse(manager.IsRegistered(e2));
			Assert.AreEqual(1, CountDescriptors(manager));
		}

		[Test]
		public void IL15_NullInvalidDefaultReferences_ExplicitBehaviour()
		{
			using var manager = new FakeEntityManager();

			// EntityRef.None is invalid and rejected everywhere without throwing.
			Assert.IsFalse(manager.HasEntity(EntityRef.None));
			Assert.IsFalse(manager.TryGetEntity(EntityRef.None, out var none));
			Assert.IsNull(none);
			Assert.IsFalse(manager.IsRegistered(EntityRef.None));
			Assert.IsFalse(manager.TryDespawn(EntityRef.None));
			Assert.IsFalse(manager.TryDespawnToStasis(EntityRef.None));
			Assert.IsFalse(manager.TryRespawn(EntityRef.None, out _, out _));

			// default(EntityRef) is a valid reference shape (Id 0), not None:
			// on an empty manager it resolves to nothing.
			Assert.AreEqual(0, default(EntityRef).Id);
			Assert.IsTrue(default(EntityRef).IsValid);
			Assert.IsFalse(manager.HasEntity(default(EntityRef)));

			// On a world-0 manager with a live slot-0-generation-0 entity, the
			// default reference resolves to it — a documented consequence of
			// IsValid being Id >= 0.
			var live = manager.Spawn(new SpawnRequest());
			Assert.AreEqual(0, live.Id);
			Assert.AreEqual(0, live.Generation);
			Assert.IsTrue(manager.HasEntity(default(EntityRef)));
			Assert.IsTrue(manager.TryGetEntity(default(EntityRef), out var resolved));
			Assert.AreEqual(live, resolved.Ref);
		}

		[Test]
		public void IL16_StasisQueriesAndRespawnReferenceValidation()
		{
			using var manager = new FakeEntityManager();

			// A live, registered entity cannot be respawned: the spawn request
			// retained since spawn collides with the in-use slot at validation.
			var live = manager.Spawn(new SpawnRequest());
			Assert.IsFalse(manager.TryRespawn(live, out _, out var error));
			Assert.AreEqual(ESpawnStage.VALIDATION, error.FailedStage);

			Assert.IsTrue(manager.TryDespawnToStasis(live));

			// Stasis leaves the registration surface: not registered, not live.
			Assert.IsFalse(manager.HasEntity(live));
			Assert.IsFalse(manager.TryGetEntity(live, out _));
			Assert.IsFalse(manager.IsRegistered(live));

			// A stale-generation reference cannot respawn the stasis identity.
			Assert.IsFalse(manager.TryRespawn(
				new EntityRef(live.Id, live.Generation + 1, live.WorldId), out _, out error));
			Assert.AreEqual(ESpawnStage.VALIDATION, error.FailedStage);

			// A foreign-world reference cannot either — and stasis survives.
			Assert.IsFalse(manager.TryRespawn(
				new EntityRef(live.Id, live.Generation, 99), out _, out error));
			Assert.AreEqual(ESpawnStage.VALIDATION, error.FailedStage);

			// The world-agnostic sentinel respawns under the stasis identity;
			// the respawned entity is stamped with the manager's world.
			Assert.IsTrue(manager.TryRespawn(
				new EntityRef(live.Id, live.Generation, -1), out var respawned, out _));
			Assert.AreEqual(live.WorldId, respawned.Ref.WorldId);
			Assert.IsTrue(respawned.IsAlive);
			Assert.IsTrue(manager.HasEntity(live));

			// The stasis record is consumed.
			Assert.IsFalse(manager.TryRespawn(live, out _, out _));
		}

		[Test]
		public void IL17_EnumerationConsistency_AfterNativeDestruction()
		{
			using var manager = new FakeEntityManager();

			var a = manager.Spawn(new SpawnRequest());
			var b = manager.Spawn(new SpawnRequest());

			KillNative(manager, a);

			// Enumeration lists registrations: both references and both
			// descriptors are still enumerated; liveness filters separately.
			Assert.AreEqual(2, CountRegistered(manager));
			Assert.AreEqual(1, CountLive(manager));
			Assert.AreEqual(2, CountDescriptors(manager));

			Assert.IsTrue(manager.TryDespawn(a));

			Assert.AreEqual(1, CountRegistered(manager));
			Assert.AreEqual(1, CountLive(manager));
			Assert.AreEqual(1, CountDescriptors(manager));
			Assert.IsTrue(manager.HasEntity(b));
			Assert.IsFalse(manager.HasEntity(a));
		}

		[Test]
		public void IL18_PostSpawnHandlerFailure_GhostIsHonestAndSlotLeaked()
		{
			using var manager = new FakeEntityManager();

			EntityRef ghostRef = EntityRef.None;
			object ghostNative = null;
			bool thrown = false;

			// One-shot: the handler stays registered, so later spawns must not
			// re-trigger the failure.
			manager.AddPostSpawnHandler(new ThrowingHandler(context =>
			{
				if (thrown)
					return;

				thrown = true;
				ghostRef = context.AllocatedRef;
				ghostNative = context.NativeEntity;
				throw new InvalidOperationException("handler failure");
			}));

			// A post-spawn handler exception propagates: the pipeline does not
			// roll it back, leaving a native entity and a slot allocation that
			// the manager never registers.
			Assert.Throws<InvalidOperationException>(
				() => manager.TrySpawn(new SpawnRequest(), out _, out _));

			// The ghost is unreachable through every query: unregistered, not
			// live, and absent from both enumerations.
			Assert.AreEqual(0, ghostRef.Id);
			Assert.IsTrue(((FakeNativeEntity)ghostNative).Alive);
			Assert.IsFalse(manager.HasEntity(ghostRef));
			Assert.IsFalse(manager.IsRegistered(ghostRef));
			Assert.IsFalse(manager.TryGetEntity(ghostRef, out _));
			Assert.AreEqual(0, CountRegistered(manager));
			Assert.AreEqual(0, manager.DestroyedCount);

			// The leaked slot is never reused: the next spawn takes the
			// following slot.
			var next = manager.Spawn(new SpawnRequest());
			Assert.AreEqual(1, next.Id);
			Assert.IsTrue(manager.HasEntity(next));
		}

		private static int CountDescriptors(IEntityManager manager)
		{
			int count = 0;

			foreach (var _ in manager.AllEntities)
				count++;

			return count;
		}

		private sealed class ThrowingHandler : IPostSpawnHandler
		{
			private readonly Action<SpawnContext> action;

			public ThrowingHandler(Action<SpawnContext> action) => this.action = action;

			public void OnPostSpawn(SpawnContext context) => action(context);
		}
	}
}