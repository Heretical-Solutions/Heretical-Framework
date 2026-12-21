using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;

using NUnit.Framework;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Snapshots;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>Integer state component for persistence proofs.</summary>
	public struct PersistenceHealth
	{
		public int Value;
	}

	/// <summary>Float state component for persistence proofs.</summary>
	public struct PersistenceVelocity
	{
		public float X;
		public float Y;
	}

	/// <summary>Float state component for persistence proofs.</summary>
	public struct PersistenceTransform
	{
		public float X;
		public float Y;
	}

	/// <summary>Reference-type component for translator-isolation proofs.</summary>
	public class PersistenceBag
	{
		public int Value;
	}

	/// <summary>Reference-type component for shareable-component proofs.</summary>
	public class PersistenceSharedBag
	{
		public int Value;
	}

	/// <summary>Reference-type component without a declared copy policy: the
	/// undeclared-rejection case.</summary>
	public class PersistenceRefTag
	{
		public int Value;
	}

	/// <summary>Integer state component for the scheduled-work barrier proofs.</summary>
	public struct PersistenceSchedulerAlpha
	{
		public int Value;
	}

	/// <summary>Integer state component for the scheduled-work barrier proofs.</summary>
	public struct PersistenceSchedulerBeta
	{
		public int Value;
	}

	/// <summary>Integer state component for the declared-exclusion proofs.</summary>
	public struct PersistenceProbeTag
	{
		public int Value;
	}

	/// <summary>
	/// Versioned universe persistence proofs over two real Arch backend
	/// managers (two separate Arch worlds) plus a probe manager with a
	/// one-shot non-debuggable-descriptor switch. Enumerated state space:
	/// schema versions (current / unknown / future) × payloads (valid / corrupt
	/// / truncated / empty / null / header-only forged / empty-domain-array
	/// forged) × universe ids (match / mismatch) × target states (empty fresh
	/// universe / live same-generation / live different-generation / disposed) ×
	/// barriers (quiescent / pending structural commands / in-flight scheduled
	/// work), plus the persistence boundaries (deterministic same-state payload,
	/// double load, save-after-restore, translator isolation and shareable
	/// values surviving the round-trip, undeclared reference types still
	/// rejected at capture, declared exclusions preserved, unresolvable
	/// component types, unregistered domains, undefined enumeration values,
	/// partial-domain coverage, oversized records, rejected stores never landing
	/// in the ring) and the external store seam's own boundaries (null /
	/// corrupt arguments, same-tick replacement, capacity eviction,
	/// non-monotonic ticks, copy-policy-identical restore, and capture/seam
	/// independence). The migration path is deliberately deferred: a
	/// single-version envelope rejects every other schema version.
	/// </summary>
	public class UniverseSnapshotPersistenceTests
	{
		private const int SimulationDomain = 1;

		private const int PresentationDomain = 2;

		private const int ProofUniverseId = 1;

		private const int RendezvousTimeoutMs = 5000;

		// ------------------------------------------------------------------
		// Setup helpers.
		// ------------------------------------------------------------------

		private static IEntityWithComponents ComponentsOf(IEntityDescriptor descriptor)
		{
			return (IEntityWithComponents)descriptor;
		}

		private static EntityUniverse CreateUniverse(
			ArchECSEntityManager simulation,
			ArchECSEntityManager presentation)
		{
			var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);
			universe.TryRegisterComponentOwnership(typeof(PersistenceHealth), SimulationDomain);
			universe.TryRegisterComponentOwnership(typeof(PersistenceTransform), PresentationDomain);
			return universe;
		}

		private static EntityUniverse CreateSchedulingUniverse(
			out ArchECSEntityManager domain1,
			out ArchECSEntityManager domain2)
		{
			domain1 = new ArchECSEntityManager(worldId: 0);
			domain2 = new ArchECSEntityManager(worldId: 1);

			var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, domain1);
			universe.TryRegisterDomain(PresentationDomain, domain2);
			universe.TryRegisterComponentOwnership(typeof(PersistenceSchedulerAlpha), SimulationDomain);
			universe.TryRegisterComponentOwnership(typeof(PersistenceSchedulerBeta), PresentationDomain);

			return universe;
		}

		private static Func<string, Type> CreateResolver()
		{
			var known = new Dictionary<string, Type>(StringComparer.Ordinal)
			{
				[typeof(PersistenceHealth).FullName] = typeof(PersistenceHealth),
				[typeof(PersistenceVelocity).FullName] = typeof(PersistenceVelocity),
				[typeof(PersistenceTransform).FullName] = typeof(PersistenceTransform),
				[typeof(PersistenceBag).FullName] = typeof(PersistenceBag),
				[typeof(PersistenceSharedBag).FullName] = typeof(PersistenceSharedBag),
				[typeof(PersistenceRefTag).FullName] = typeof(PersistenceRefTag),
				[typeof(PersistenceSchedulerAlpha).FullName] = typeof(PersistenceSchedulerAlpha),
				[typeof(PersistenceSchedulerBeta).FullName] = typeof(PersistenceSchedulerBeta),
				[typeof(PersistenceProbeTag).FullName] = typeof(PersistenceProbeTag)
			};

			return name => known.TryGetValue(name, out var type) ? type : null;
		}

		private static int ReadHealth(EntityUniverse universe, UniverseEntityRef entity)
		{
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			return ComponentsOf(descriptor).TryGetComponent<PersistenceHealth>(out var health)
				? health.Value
				: -1;
		}

		private static UniverseAccessDeclaration ReadDeclaration(int domainId, params Type[] readTypes)
		{
			return new UniverseAccessDeclaration(
				new[] { new UniverseDomainAccess(domainId, readTypes, null) },
				false);
		}

		private static UniverseAccessDeclaration WriteDeclaration(int domainId, params Type[] writeTypes)
		{
			return new UniverseAccessDeclaration(
				new[] { new UniverseDomainAccess(domainId, null, writeTypes) },
				false);
		}

		private static void WriteToDomain(
			UniverseOperationContext context,
			int domainId,
			Type componentType,
			Func<object> componentFactory)
		{
			if (!context.TryGetDomainManager(domainId, out var manager))
				return;

			foreach (var entityRef in manager.AllRefs.ToArray())
			{
				if (!manager.HasEntity(entityRef))
					continue;

				if (!manager.TryGetEntity(entityRef, out var descriptor))
					continue;

				if (!(descriptor is IEntityWithComponents components))
					continue;

				var value = componentFactory();

				if (components.HasComponent(componentType))
					components.TryReplaceComponent(componentType, value);
				else
					components.TryAddComponent(componentType, value);
			}
		}

		private static byte[] Tamper(byte[] payload, Action<UniverseSnapshotRecord> mutate)
		{
			var options = new JsonSerializerOptions { IncludeFields = true };
			var record = JsonSerializer.Deserialize<UniverseSnapshotRecord>(payload, options);
			mutate(record);
			return JsonSerializer.SerializeToUtf8Bytes(record, options);
		}

		private static WorldSnapshot NewWorld(uint tick, int worldId, params EntitySnapshot[] entities)
		{
			return new WorldSnapshot
			{
				Tick = tick,
				WorldId = worldId,
				Entities = entities,
				ExcludedEntityRefs = Array.Empty<EntityRef>()
			};
		}

		// ------------------------------------------------------------------
		// Round-trip: capture → persist → load → restore → complete declared
		// state equals the captured snapshot (two domains, real Arch worlds).
		// ------------------------------------------------------------------

		[Test]
		public void Persistence_RoundTrip_TwoArchDomains_CompleteDeclaredStateEquals()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TryRegisterProjectedComponent(
				typeof(PersistenceHealth), SimulationDomain, PresentationDomain);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);

			universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor);
			ComponentsOf(simDescriptor).TryAddComponent(new PersistenceHealth { Value = 7 });
			ComponentsOf(simDescriptor).TryAddComponent(new PersistenceVelocity { X = 1f, Y = 1f });

			universe.TryResolveLive(entity, PresentationDomain, out var presentationDescriptor);
			ComponentsOf(presentationDescriptor).TryAddComponent(new PersistenceTransform { X = 1f, Y = 2f });

			var bridge = new WorldBridge(simulation, presentation, new[] { typeof(PersistenceVelocity) });
			Assert.IsTrue(universe.TryRegisterProjection(bridge, SimulationDomain));
			bridge.Sync();

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(5);

			store.TryGet(5, out var captured);
			Assert.AreEqual(1, captured.CanonicalEntities.Length);
			Assert.AreEqual(2, captured.Domains.Length);

			universe.TryGetMembership(entity, PresentationDomain, out var capturedMembership);
			long capturedToken = capturedMembership.OperationToken;

			// Mutate both domains and the canonical mappings.
			ComponentsOf(simDescriptor).TryReplaceComponent(new PersistenceHealth { Value = 42 });
			ComponentsOf(presentationDescriptor).TryReplaceComponent(new PersistenceTransform { X = 9f, Y = 2f });
			Assert.IsTrue(universe.TryDetachDomain(entity, PresentationDomain));
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var extra, out _);

			Assert.IsTrue(persistence.Load(payload));

			Assert.AreEqual(7, ReadHealth(universe, entity),
				"The simulation domain value is restored to the captured state");
			universe.TryResolveLive(entity, PresentationDomain, out var restoredPresentation);
			ComponentsOf(restoredPresentation).TryGetComponent<PersistenceTransform>(out var restoredTransform);
			Assert.AreEqual(1f, restoredTransform.X);
			Assert.AreEqual(2f, restoredTransform.Y,
				"The presentation domain value is restored to the captured state");

			universe.TryGetMembership(entity, PresentationDomain, out var restoredMembership);
			Assert.AreEqual(capturedToken, restoredMembership.OperationToken,
				"The membership is restored with its captured operation token");
			Assert.IsFalse(universe.IsCanonicalAlive(extra),
				"The canonical entity spawned after capture is removed by the restore");
			Assert.IsTrue(universe.IsCanonicalAlive(entity));

			// Re-capture and compare the complete declared state.
			store.Capture(5);
			store.TryGet(5, out var recaptured);
			Assert.IsTrue(captured.StateEquals(recaptured),
				"The restored universe must equal the captured snapshot in every declared value and mapping");
		}

		[Test]
		public void Persistence_SaveTwiceSameState_IdenticalPayload()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());

			var first = persistence.Save(5);
			var second = persistence.Save(5);

			Assert.AreEqual(first.Length, second.Length);
			CollectionAssert.AreEqual(first, second,
				"The same captured state serializes to the same payload within a runtime");
		}

		[Test]
		public void Persistence_LoadIntoFreshUniverse_EmptyRings_RestoresCapturedState()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var sourceUniverse = CreateUniverse(simulation, presentation);

			sourceUniverse.TryRegisterProjectedComponent(
				typeof(PersistenceHealth), SimulationDomain, PresentationDomain);
			sourceUniverse.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			sourceUniverse.TryAttachDomain(entity, PresentationDomain);

			sourceUniverse.TryResolveLive(entity, SimulationDomain, out var simDescriptor);
			ComponentsOf(simDescriptor).TryAddComponent(new PersistenceHealth { Value = 7 });
			sourceUniverse.TryResolveLive(entity, PresentationDomain, out var presentationDescriptor);
			ComponentsOf(presentationDescriptor).TryAddComponent(new PersistenceTransform { X = 1f, Y = 2f });

			var sourceBridge = new WorldBridge(simulation, presentation, new[] { typeof(PersistenceVelocity) });
			Assert.IsTrue(sourceUniverse.TryRegisterProjection(sourceBridge, SimulationDomain));
			sourceBridge.Sync();

			var sourceStore = new UniverseSnapshotStore(sourceUniverse);
			var sourcePersistence = new UniverseSnapshotPersistence(sourceStore, CreateResolver());
			var payload = sourcePersistence.Save(3);
			sourceStore.TryGet(3, out var captured);

			// The primary use case: a fresh universe with the same universe id,
			// the same domain world identities, and the same registrations,
			// with empty rings.
			using var freshSimulation = new ArchECSEntityManager(worldId: 0);
			using var freshPresentation = new ArchECSEntityManager(worldId: 1);
			using var freshUniverse = CreateUniverse(freshSimulation, freshPresentation);
			freshUniverse.TryRegisterProjectedComponent(
				typeof(PersistenceHealth), SimulationDomain, PresentationDomain);
			var freshBridge = new WorldBridge(freshSimulation, freshPresentation, new[] { typeof(PersistenceVelocity) });
			Assert.IsTrue(freshUniverse.TryRegisterProjection(freshBridge, SimulationDomain));

			var freshStore = new UniverseSnapshotStore(freshUniverse);
			var freshPersistence = new UniverseSnapshotPersistence(freshStore, CreateResolver());

			Assert.IsTrue(freshPersistence.Load(payload));

			Assert.AreEqual(7, ReadHealth(freshUniverse, entity),
				"The fresh universe holds the captured simulation value");
			freshUniverse.TryResolveLive(entity, PresentationDomain, out var freshPresentationDescriptor);
			ComponentsOf(freshPresentationDescriptor).TryGetComponent<PersistenceTransform>(out var freshTransform);
			Assert.AreEqual(1f, freshTransform.X);
			Assert.AreEqual(2f, freshTransform.Y);
			Assert.IsTrue(freshUniverse.IsCanonicalAlive(entity));

			freshStore.Capture(3);
			freshStore.TryGet(3, out var freshCaptured);
			Assert.IsTrue(captured.StateEquals(freshCaptured),
				"The restored fresh universe equals the captured snapshot");

			freshUniverse.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var next, out _);
			Assert.AreEqual(captured.NextCanonicalId, next.Id,
				"The restored allocator hands out the captured next id");
		}

		[Test]
		public void Persistence_SaveAfterRestore_ProducesLoadablePayload()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var sourceUniverse = CreateUniverse(simulation, presentation);

			sourceUniverse.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			sourceUniverse.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var sourceStore = new UniverseSnapshotStore(sourceUniverse);
			var sourcePersistence = new UniverseSnapshotPersistence(sourceStore, CreateResolver());
			var payload = sourcePersistence.Save(3);
			sourceStore.TryGet(3, out var captured);

			using var freshSimulation = new ArchECSEntityManager(worldId: 0);
			using var freshPresentation = new ArchECSEntityManager(worldId: 1);
			using var freshUniverse = CreateUniverse(freshSimulation, freshPresentation);
			var freshStore = new UniverseSnapshotStore(freshUniverse);
			var freshPersistence = new UniverseSnapshotPersistence(freshStore, CreateResolver());

			Assert.IsTrue(freshPersistence.Load(payload));

			var afterRestore = freshPersistence.Save(4);
			Assert.IsTrue(freshPersistence.Load(afterRestore),
				"A save taken after a restore produces a loadable payload");

			freshStore.Capture(4);
			freshStore.TryGet(4, out var recaptured);
			Assert.IsTrue(captured.StateEquals(recaptured),
				"The post-restore state still equals the captured snapshot");
		}

		[Test]
		public void Persistence_DoubleLoad_SamePayload_Idempotent()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var sourceUniverse = CreateUniverse(simulation, presentation);

			sourceUniverse.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			sourceUniverse.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var sourceStore = new UniverseSnapshotStore(sourceUniverse);
			var sourcePersistence = new UniverseSnapshotPersistence(sourceStore, CreateResolver());
			var payload = sourcePersistence.Save(3);
			sourceStore.TryGet(3, out var captured);

			using var freshSimulation = new ArchECSEntityManager(worldId: 0);
			using var freshPresentation = new ArchECSEntityManager(worldId: 1);
			using var freshUniverse = CreateUniverse(freshSimulation, freshPresentation);
			var freshStore = new UniverseSnapshotStore(freshUniverse);
			var freshPersistence = new UniverseSnapshotPersistence(freshStore, CreateResolver());

			Assert.IsTrue(freshPersistence.Load(payload));
			Assert.IsTrue(freshPersistence.Load(payload),
				"Loading the same payload twice is a documented idempotent rebuild");

			Assert.AreEqual(7, ReadHealth(freshUniverse, entity),
				"The state converges after the repeated load");

			freshStore.Capture(3);
			freshStore.TryGet(3, out var freshCaptured);
			Assert.IsTrue(captured.StateEquals(freshCaptured));
		}

		// ------------------------------------------------------------------
		// Schema version validation.
		// ------------------------------------------------------------------

		[Test]
		public void Persistence_UnknownSchemaVersion_Rejected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);

			var tampered = Tamper(payload, record => record.SchemaVersion = 0);
			ComponentsOf(descriptor).TryReplaceComponent(new PersistenceHealth { Value = 99 });

			Assert.IsFalse(persistence.Load(tampered),
				"A record with an unknown schema version is rejected");
			Assert.AreEqual(99, ReadHealth(universe, entity), "The rejected load writes nothing");
		}

		[Test]
		public void Persistence_FutureSchemaVersion_Rejected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);

			var tampered = Tamper(payload, record => record.SchemaVersion = 2);
			ComponentsOf(descriptor).TryReplaceComponent(new PersistenceHealth { Value = 99 });

			Assert.IsFalse(persistence.Load(tampered),
				"A record with a future schema version is rejected");
			Assert.AreEqual(99, ReadHealth(universe, entity), "The rejected load writes nothing");
		}

		// ------------------------------------------------------------------
		// Universe identity.
		// ------------------------------------------------------------------

		[Test]
		public void Persistence_ForeignUniverseRecord_Rejected_NoWrites()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);

			var tampered = Tamper(payload, record => record.UniverseId = ProofUniverseId + 1);
			ComponentsOf(descriptor).TryReplaceComponent(new PersistenceHealth { Value = 99 });

			Assert.IsFalse(persistence.Load(tampered), "A record from another universe is rejected");
			Assert.AreEqual(99, ReadHealth(universe, entity), "The rejected load writes nothing");
		}

		[Test]
		public void Persistence_HeaderOnlyForgedPayload_Rejected_NoWrites()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());

			// A header-only payload (version, tick, universe id) with no
			// declared collections: the structural gate rejects it before any
			// ring write — the universe is not wiped and the record does not
			// land in the ring.
			var forged = Encoding.UTF8.GetBytes(
				$"{{\"SchemaVersion\":1,\"Tick\":7,\"UniverseId\":{ProofUniverseId}}}");
			ComponentsOf(descriptor).TryReplaceComponent(new PersistenceHealth { Value = 99 });

			Assert.IsFalse(persistence.Load(forged),
				"A header-only forged record is rejected by the structural gate");
			Assert.IsFalse(store.TryGet(7, out _), "The forged record never lands in the ring");
			Assert.AreEqual(99, ReadHealth(universe, entity), "The rejected load writes nothing");
			Assert.IsTrue(universe.IsCanonicalRegistered(entity),
				"The canonical registry is not wiped by the rejected load");
		}

		[Test]
		public void Persistence_EmptyDomainArrayAgainstRegisteredDomains_Rejected_NoWrites()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);

			// A record whose captured domain set is empty cannot cover the
			// universe's registered domains: the coverage gate rejects it
			// before any ring write.
			var forged = Tamper(payload, record => record.Domains = Array.Empty<PersistedUniverseDomain>());
			ComponentsOf(descriptor).TryReplaceComponent(new PersistenceHealth { Value = 99 });

			Assert.IsFalse(persistence.Load(forged),
				"A record covering no registered domain is rejected by the coverage gate");
			Assert.IsTrue(store.TryGet(1, out var retained));
			Assert.AreEqual(2, retained.Domains.Length,
				"The forged record does not overwrite the captured record");
			Assert.AreEqual(99, ReadHealth(universe, entity), "The rejected load writes nothing");
			Assert.IsTrue(universe.IsCanonicalRegistered(entity),
				"The canonical registry is not wiped by the rejected load");
		}

		[Test]
		public void Persistence_UndefinedEnumValue_Rejected_NoWrites()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);

			var tampered = Tamper(payload, record =>
				record.Domains[0].World.Entities[0].Ownership = (EEntityOwnership)999);
			ComponentsOf(descriptor).TryReplaceComponent(new PersistenceHealth { Value = 99 });

			Assert.IsFalse(persistence.Load(tampered),
				"A record carrying an undefined enumeration value is rejected honestly");
			Assert.AreEqual(99, ReadHealth(universe, entity), "The rejected load writes nothing");
		}

		[Test]
		public void Persistence_RecordCoveringOnlyOneRegisteredDomain_Rejected_NoWrites()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);

			// A record capturing only the simulation domain cannot cover the
			// universe's registered presentation domain: the coverage gate
			// rejects it before any ring write.
			var forged = Tamper(payload, record =>
				record.Domains = new[] { record.Domains[0] });
			ComponentsOf(descriptor).TryReplaceComponent(new PersistenceHealth { Value = 99 });

			Assert.IsFalse(persistence.Load(forged),
				"A record covering only one registered domain is rejected");
			Assert.AreEqual(99, ReadHealth(universe, entity), "The rejected load writes nothing");
		}

		// ------------------------------------------------------------------
		// Corrupt, truncated, empty, and null payloads.
		// ------------------------------------------------------------------

		[Test]
		public void Persistence_EmptyPayload_Rejected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);
			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());

			Assert.IsFalse(persistence.Load(Array.Empty<byte>()),
				"An empty payload is rejected honestly");
		}

		[Test]
		public void Persistence_NullPayload_Throws()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);
			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());

			Assert.Throws<ArgumentNullException>(() => persistence.Load(null));
		}

		[Test]
		public void Persistence_TruncatedPayload_Rejected_NoWrites()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);

			var truncated = new byte[payload.Length / 2];
			Array.Copy(payload, truncated, truncated.Length);
			ComponentsOf(descriptor).TryReplaceComponent(new PersistenceHealth { Value = 99 });

			Assert.IsFalse(persistence.Load(truncated),
				"A truncated payload is rejected honestly");
			Assert.AreEqual(99, ReadHealth(universe, entity), "The rejected load writes nothing");
		}

		[Test]
		public void Persistence_CorruptPayload_Rejected_NoWrites()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			persistence.Save(1);
			ComponentsOf(descriptor).TryReplaceComponent(new PersistenceHealth { Value = 99 });

			var garbage = Encoding.UTF8.GetBytes("this is not a universe snapshot payload");
			Assert.IsFalse(persistence.Load(garbage), "A corrupt payload is rejected honestly");

			var emptyEnvelope = Encoding.UTF8.GetBytes("{}");
			Assert.IsFalse(persistence.Load(emptyEnvelope),
				"A valid-JSON envelope without the version field is rejected");

			Assert.AreEqual(99, ReadHealth(universe, entity), "The rejected loads write nothing");
		}

		[Test]
		public void Persistence_UnresolvableComponentType_Rejected_NoWrites()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);

			var tampered = Tamper(payload, record =>
				record.Domains[0].World.Entities[0].Components[0].Type =
					"HereticalSolutions.Entities.Tests.NoSuchComponentType");
			ComponentsOf(descriptor).TryReplaceComponent(new PersistenceHealth { Value = 99 });

			Assert.IsFalse(persistence.Load(tampered),
				"A record carrying an unresolvable component type is rejected honestly");
			Assert.AreEqual(99, ReadHealth(universe, entity), "The rejected load writes nothing");
		}

		// ------------------------------------------------------------------
		// Barrier integration: the save composes over the capture barrier.
		// ------------------------------------------------------------------

		[Test]
		public void Save_WithPendingStructuralCommands_Throws_NoPayload()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			universe.QueueSpawn(new SpawnRequest(), SimulationDomain);

			Assert.Throws<InvalidOperationException>(() => persistence.Save(1));
			Assert.IsFalse(store.TryGet(1, out _), "A rejected save never lands in the ring");

			universe.DrainStructuralCommands();
			var payload = persistence.Save(1);
			Assert.IsTrue(payload.Length > 0,
				"The quiescent save after the queue drains succeeds");
		}

		[Test]
		public void Save_WithInFlightScheduledWork_Throws()
		{
			var universe = CreateSchedulingUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out _, out _);
				universe.TrySpawnCanonical(new SpawnRequest(), PresentationDomain, out _, out _);

				var store = new UniverseSnapshotStore(universe);
				var persistence = new UniverseSnapshotPersistence(store, CreateResolver());

				using var holderStarted = new ManualResetEventSlim(false);
				using var releaseHolder = new ManualResetEventSlim(false);
				var saveRejected = false;

				UniverseTickOperationBody holderBody = context =>
				{
					holderStarted.Set();
					releaseHolder.Wait(RendezvousTimeoutMs);
				};

				UniverseTickOperationBody savingBody = context =>
				{
					// Wait until the holder is provably in flight, then attempt
					// the save: the barrier must reject it.
					holderStarted.Wait(RendezvousTimeoutMs);

					try
					{
						persistence.Save(0);
					}
					catch (InvalidOperationException)
					{
						saveRejected = true;
					}

					releaseHolder.Set();
				};

				universe.ScheduleTickOperation(1, ReadDeclaration(SimulationDomain), holderBody);
				universe.ScheduleTickOperation(2, ReadDeclaration(PresentationDomain), savingBody);

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				Assert.IsTrue(saveRejected,
					"A save during in-flight scheduled work must be rejected by the barrier");
				Assert.IsFalse(store.TryGet(0, out _), "The rejected save never lands in the ring");
			}
		}

		[Test]
		public void Save_QuiescentAfterCompletedTick_Succeeds()
		{
			var universe = CreateSchedulingUniverse(out var domain1, out var domain2);
			using (universe)
			using (domain1)
			using (domain2)
			{
				universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out _, out _);

				var store = new UniverseSnapshotStore(universe);
				var persistence = new UniverseSnapshotPersistence(store, CreateResolver());

				universe.ScheduleTickOperation(
					1, WriteDeclaration(SimulationDomain, typeof(PersistenceSchedulerAlpha)),
					context => WriteToDomain(context, SimulationDomain, typeof(PersistenceSchedulerAlpha),
						() => new PersistenceSchedulerAlpha { Value = 41 }));

				Assert.IsTrue(universe.TryRunScheduledTick(0));

				// A completed tick leaves the universe quiescent, so the save
				// composes over the capture barrier without rejection.
				var payload = persistence.Save(0);
				Assert.IsTrue(payload.Length > 0);
				Assert.IsTrue(store.TryGet(0, out _));
			}
		}

		[Test]
		public void Save_AfterDispose_Throws()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			universe.Dispose();

			Assert.Throws<InvalidOperationException>(() => persistence.Save(1));
		}

		[Test]
		public void Save_UndeclaredReferenceType_Throws_NoPayload()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceRefTag { Value = 1 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());

			Assert.Throws<InvalidOperationException>(() => persistence.Save(1));
			Assert.IsFalse(store.TryGet(1, out _),
				"The undeclared reference type is still rejected at capture; the ring is unchanged");
		}

		// ------------------------------------------------------------------
		// Reference-type component handling per the declared copy policy.
		// ------------------------------------------------------------------

		[Test]
		public void Persistence_TranslatorBackedReferenceComponent_SurvivesRoundTrip()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var store = new UniverseSnapshotStore(universe);
			store.RegisterCopyTranslator(SimulationDomain, typeof(PersistenceBag), value =>
				new PersistenceBag { Value = ((PersistenceBag)value).Value });

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			var liveBag = new PersistenceBag { Value = 5 };
			ComponentsOf(descriptor).TryAddComponent(liveBag);

			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(2);

			// Mutate the live value after capture: the captured record holds
			// the translator-isolated copy.
			liveBag.Value = 99;

			Assert.IsTrue(persistence.Load(payload));

			universe.TryResolveLive(entity, SimulationDomain, out var restoredDescriptor);
			ComponentsOf(restoredDescriptor).TryGetComponent<PersistenceBag>(out var restoredBag);
			Assert.AreEqual(5, restoredBag.Value,
				"The translator-isolated captured value survives the round-trip");
			Assert.IsFalse(ReferenceEquals(restoredBag, liveBag),
				"The restored value is an isolated copy, not the pre-save live instance");

			// The translator isolation survives the restore: mutating the live
			// value does not touch the retained record.
			restoredBag.Value = 77;
			store.TryGet(2, out var retained);
			Assert.AreEqual(5, ((PersistenceBag)retained.Domains[0].World.Entities[0].Components[0].Value).Value,
				"The retained record is not aliased with the live state");
		}

		[Test]
		public void Persistence_ShareableComponent_RoundTripsAsCapturedValue()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var store = new UniverseSnapshotStore(universe);
			store.AllowSharedComponent(SimulationDomain, typeof(PersistenceSharedBag));

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			var liveBag = new PersistenceSharedBag { Value = 3 };
			ComponentsOf(descriptor).TryAddComponent(liveBag);

			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(2);

			// The in-memory record aliases the live shared value.
			liveBag.Value = 88;
			store.TryGet(2, out var aliased);
			Assert.AreEqual(88,
				((PersistenceSharedBag)aliased.Domains[0].World.Entities[0].Components[0].Value).Value,
				"The in-memory record aliases the live shared value");

			// The payload carries the value captured at save time; the
			// in-memory aliasing promise does not extend across the boundary.
			Assert.IsTrue(persistence.Load(payload));

			universe.TryResolveLive(entity, SimulationDomain, out var restoredDescriptor);
			ComponentsOf(restoredDescriptor).TryGetComponent<PersistenceSharedBag>(out var restoredBag);
			Assert.AreEqual(3, restoredBag.Value,
				"The shareable value round-trips as the value captured at save time");
		}

		// ------------------------------------------------------------------
		// Declared exclusions survive the round-trip.
		// ------------------------------------------------------------------

		[Test]
		public void Persistence_DeclaredExclusions_SurviveRoundTrip()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var probe = new SnapshotProbeManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, probe);
			universe.TryRegisterComponentOwnership(typeof(PersistenceHealth), SimulationDomain);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var capturedEntity, out _);
			universe.TryResolveLive(capturedEntity, SimulationDomain, out var simDescriptor);
			ComponentsOf(simDescriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			probe.NextSpawnNonDebuggable = true;
			universe.TrySpawnCanonical(new SpawnRequest(), PresentationDomain, out var excludedEntity, out _);

			universe.TryGetMembership(excludedEntity, PresentationDomain, out var excludedMembership);
			probe.TryGetEntity(excludedMembership.DomainRef, out var excludedDescriptor);
			Assert.IsFalse(excludedDescriptor is IDebuggableEntityDescriptor,
				"Test precondition: the excluded entity exposes no enumeration facet");

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(3);

			store.TryGet(3, out var captured);
			Assert.AreEqual(1, captured.Domains[1].World.ExcludedEntityRefs.Length,
				"The declared exclusion is captured");

			// Mutate both entities after save.
			ComponentsOf(simDescriptor).TryReplaceComponent(new PersistenceHealth { Value = 99 });
			probe.TryGetEntity(excludedMembership.DomainRef, out var excludedLive);
			((IEntityWithComponents)excludedLive).TryAddComponent(new PersistenceProbeTag { Value = 77 });

			Assert.IsTrue(persistence.Load(payload));

			Assert.AreEqual(7, ReadHealth(universe, capturedEntity),
				"The captured entity is reconciled to the captured state");
			probe.TryGetEntity(excludedMembership.DomainRef, out var restoredExcluded);
			Assert.IsTrue(((IReadOnlyEntityWithComponents)restoredExcluded)
				.TryGetComponent<PersistenceProbeTag>(out var tag));
			Assert.AreEqual(77, tag.Value,
				"The declared exclusion is preserved with its post-capture state");
		}

		// ------------------------------------------------------------------
		// The external store seam: argument honesty, retention rules, and
		// copy-policy-identical restore.
		// ------------------------------------------------------------------

		[Test]
		public void TryStore_NullSnapshot_Throws()
		{
			using var manager = new ArchECSEntityManager(worldId: 0);
			var ring = new SnapshotRingBuffer(manager, capacity: 8);

			Assert.Throws<ArgumentNullException>(() => ring.TryStore(1, null));
		}

		[Test]
		public void TryStore_CorruptSnapshotArguments_Rejected()
		{
			using var manager = new ArchECSEntityManager(worldId: 0);
			var ring = new SnapshotRingBuffer(manager, capacity: 8);

			Assert.IsFalse(ring.TryStore(1, new WorldSnapshot
			{
				Tick = 1,
				WorldId = 0,
				Entities = null,
				ExcludedEntityRefs = Array.Empty<EntityRef>()
			}), "A null entity array is rejected");

			Assert.IsFalse(ring.TryStore(2, NewWorld(1, 0)),
				"A snapshot whose tick disagrees with the supplied tick is rejected");

			Assert.IsFalse(ring.TryStore(1, new WorldSnapshot
			{
				Tick = 1,
				WorldId = 0,
				Entities = new[]
				{
					new EntitySnapshot
					{
						Ref = new EntityRef(0, 0, 0),
						Ownership = EEntityOwnership.NONE,
						Components = null
					}
				},
				ExcludedEntityRefs = Array.Empty<EntityRef>()
			}), "An entity with a null component array is rejected");

			Assert.IsFalse(ring.TryGet(1, out _), "The rejected stores never land in the ring");
		}

		[Test]
		public void TryStore_SameTick_ReplacesEarlierRecord()
		{
			using var manager = new ArchECSEntityManager(worldId: 0);
			var ring = new SnapshotRingBuffer(manager, capacity: 8);

			manager.TrySpawn(new SpawnRequest(), out var descriptor, out _);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 1 });
			ring.Capture(1);

			var replacement = new WorldSnapshot
			{
				Tick = 1,
				WorldId = manager.WorldId,
				Entities = new[]
				{
					new EntitySnapshot
					{
						Ref = descriptor.Ref,
						Ownership = EEntityOwnership.NONE,
						Components = new[]
						{
							new CapturedComponent
							{
								Type = typeof(PersistenceHealth),
								Value = new PersistenceHealth { Value = 2 }
							}
						}
					}
				},
				ExcludedEntityRefs = Array.Empty<EntityRef>()
			};

			Assert.IsTrue(ring.TryStore(1, replacement));
			Assert.IsTrue(ring.Restore(1));

			ComponentsOf(descriptor).TryGetComponent<PersistenceHealth>(out var health);
			Assert.AreEqual(2, health.Value,
				"The stored record replaced the captured one for the same tick, mirroring re-capture");
		}

		[Test]
		public void TryStore_BeyondCapacity_EvictsOldestPerCaptureRules()
		{
			using var manager = new ArchECSEntityManager(worldId: 0);
			var ring = new SnapshotRingBuffer(manager, capacity: 2);

			Assert.IsTrue(ring.TryStore(1, NewWorld(1, 0)));
			Assert.IsTrue(ring.TryStore(2, NewWorld(2, 0)));
			Assert.IsTrue(ring.TryStore(3, NewWorld(3, 0)));

			Assert.IsFalse(ring.TryGet(1, out _),
				"Storing beyond capacity evicts the oldest tick, as a capture does");
			Assert.IsTrue(ring.TryGet(2, out _));
			Assert.IsTrue(ring.TryGet(3, out _));
		}

		[Test]
		public void TryStore_OlderThanOldestTick_StoresWithoutEviction()
		{
			using var manager = new ArchECSEntityManager(worldId: 0);
			var ring = new SnapshotRingBuffer(manager, capacity: 8);

			Assert.IsTrue(ring.TryStore(5, NewWorld(5, 0)));
			Assert.IsTrue(ring.TryStore(3, NewWorld(3, 0)),
				"A tick older than the newest retained tick is stored: retention is by capacity, not monotonicity");
			Assert.IsTrue(ring.TryGet(5, out _));
			Assert.IsTrue(ring.TryGet(3, out _));
			Assert.AreEqual(5u, ring.NewestTick);
		}

		[Test]
		public void TryStore_Restore_AppliesCopyPolicyIdentically()
		{
			using var manager = new ArchECSEntityManager(worldId: 0);
			var ring = new SnapshotRingBuffer(manager, capacity: 8);
			ring.RegisterCopyTranslator(typeof(PersistenceBag), value =>
				new PersistenceBag { Value = ((PersistenceBag)value).Value });

			manager.TrySpawn(new SpawnRequest(), out var descriptor, out _);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceBag { Value = 9 });

			var injected = new WorldSnapshot
			{
				Tick = 1,
				WorldId = manager.WorldId,
				Entities = new[]
				{
					new EntitySnapshot
					{
						Ref = descriptor.Ref,
						Ownership = EEntityOwnership.NONE,
						Components = new[]
						{
							new CapturedComponent
							{
								Type = typeof(PersistenceBag),
								Value = new PersistenceBag { Value = 5 }
							}
						}
					}
				},
				ExcludedEntityRefs = Array.Empty<EntityRef>()
			};

			Assert.IsTrue(ring.TryStore(1, injected));
			Assert.IsTrue(ring.Restore(1));

			ComponentsOf(descriptor).TryGetComponent<PersistenceBag>(out var restored);
			Assert.AreEqual(5, restored.Value,
				"The injected record restores through the declared copy policy");

			restored.Value = 77;
			ring.TryGet(1, out var retained);
			Assert.AreEqual(5, ((PersistenceBag)retained.Entities[0].Components[0].Value).Value,
				"The translator isolation survives the injected-snapshot restore");
		}

		[Test]
		public void CaptureThenTryStoreDifferentTick_RestoreEachIndependently()
		{
			using var manager = new ArchECSEntityManager(worldId: 0);
			var ring = new SnapshotRingBuffer(manager, capacity: 8);

			manager.TrySpawn(new SpawnRequest(), out var descriptor, out _);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 1 });
			ring.Capture(1);

			var second = new WorldSnapshot
			{
				Tick = 2,
				WorldId = manager.WorldId,
				Entities = new[]
				{
					new EntitySnapshot
					{
						Ref = descriptor.Ref,
						Ownership = EEntityOwnership.NONE,
						Components = new[]
						{
							new CapturedComponent
							{
								Type = typeof(PersistenceHealth),
								Value = new PersistenceHealth { Value = 2 }
							}
						}
					}
				},
				ExcludedEntityRefs = Array.Empty<EntityRef>()
			};
			Assert.IsTrue(ring.TryStore(2, second));

			Assert.IsTrue(ring.Restore(1));
			ComponentsOf(descriptor).TryGetComponent<PersistenceHealth>(out var first);
			Assert.AreEqual(1, first.Value);

			Assert.IsTrue(ring.Restore(2));
			ComponentsOf(descriptor).TryGetComponent<PersistenceHealth>(out var secondValue);
			Assert.AreEqual(2, secondValue.Value,
				"The captured and stored records restore independently: settled behavior unchanged");
		}

		// ------------------------------------------------------------------
		// Adversarial target states.
		// ------------------------------------------------------------------

		[Test]
		public void Load_IntoUniverseWithLiveDifferentGenerationEntities_RestoresCapturedAllocator()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var original, out _);

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);

			// Retire the captured slot and recycle it: a live entity with a
			// different generation now occupies the canonical slot.
			Assert.IsTrue(universe.TryDespawnCanonical(original));
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var replacement, out _);
			Assert.AreEqual(original.Id, replacement.Id);
			Assert.AreEqual(original.Generation + 1, replacement.Generation);
			Assert.IsTrue(universe.IsCanonicalAlive(replacement));

			Assert.IsTrue(persistence.Load(payload));

			Assert.IsTrue(universe.IsCanonicalAlive(original),
				"The captured canonical entity is restored under its original generation");
			Assert.IsFalse(universe.IsCanonicalAlive(replacement),
				"The recycled replacement spawned after capture is removed");
			universe.TryResolveLive(original, SimulationDomain, out var restored);
			Assert.AreEqual(original.Generation, restored.Ref.Generation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var next, out _);
			Assert.AreEqual(1, next.Id, "The restored allocator hands out the captured next id");
		}

		[Test]
		public void Load_DisposedUniverse_ReturnsFalse()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);

			universe.Dispose();

			Assert.IsFalse(persistence.Load(payload),
				"A disposed universe rejects the load honestly");
		}

		[Test]
		public void Load_RecordWithUnregisteredDomain_Rejected_NoWrites()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);

			var tampered = Tamper(payload, record =>
			{
				var entities = new List<PersistedCanonicalEntity>(record.CanonicalEntities)
				{
					new PersistedCanonicalEntity
					{
						Id = 500,
						Generation = 0,
						UniverseId = ProofUniverseId,
						Scope = EEntityScope.LOCAL_SIM,
						PrimaryDomainId = 99,
						Memberships = Array.Empty<PersistedDomainMembership>()
					}
				};
				record.CanonicalEntities = entities.ToArray();
			});
			ComponentsOf(descriptor).TryReplaceComponent(new PersistenceHealth { Value = 99 });

			Assert.IsFalse(persistence.Load(tampered),
				"A record naming an unregistered domain is rejected by the restore-plan validation");
			Assert.AreEqual(99, ReadHealth(universe, entity), "The rejected load writes nothing");
		}

		[Test]
		public void Load_OversizedRecordWithForeignUniverse_Rejected_NoWrites()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);

			// The envelope imposes no size limit; an oversized record from a
			// foreign universe is rejected at the identity check without
			// deep processing.
			var tampered = Tamper(payload, record =>
			{
				record.UniverseId = ProofUniverseId + 1;

				var entities = new List<PersistedCanonicalEntity>(record.CanonicalEntities);
				for (int i = 0; i < 10_000; i++)
				{
					entities.Add(new PersistedCanonicalEntity
					{
						Id = 1000 + i,
						Generation = 0,
						UniverseId = ProofUniverseId + 1,
						Scope = EEntityScope.LOCAL_SIM,
						PrimaryDomainId = SimulationDomain,
						Memberships = Array.Empty<PersistedDomainMembership>()
					});
				}

				record.CanonicalEntities = entities.ToArray();
			});
			ComponentsOf(descriptor).TryReplaceComponent(new PersistenceHealth { Value = 99 });

			Assert.IsFalse(persistence.Load(tampered),
				"The oversized foreign record is rejected honestly");
			Assert.AreEqual(99, ReadHealth(universe, entity), "The rejected load writes nothing");
		}

		// ------------------------------------------------------------------
		// Relation persistence: the captured relation edges are declared
		// state — round-trip restored, structurally validated before any
		// write, and keep-stale edges restored verbatim.
		// ------------------------------------------------------------------

		[Test]
		public void Persistence_RelationsRoundTrip_RestoredToCapturedState()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var source, out _);
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var target, out _);
			universe.TryAttachDomain(target, PresentationDomain);

			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));
			Assert.IsTrue(universe.TryAddRelation(target, "mirrors", source));

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);
			store.TryGet(1, out var captured);

			Assert.AreEqual(2, captured.Relations.Length,
				"The save emits every captured relation edge");

			// Mutate the relation state after the save.
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var extra, out _);
			Assert.IsTrue(universe.TryAddRelation(source, "extra", extra));
			Assert.IsTrue(universe.TryRemoveRelation(target, "mirrors"));

			Assert.IsTrue(persistence.Load(payload));

			Assert.IsTrue(universe.TryGetRelation(source, "targets", out var stored));
			Assert.AreEqual(target, stored, "The captured edge is restored");
			Assert.IsTrue(universe.TryGetRelation(target, "mirrors", out _),
				"The edge removed after the save is restored to its captured state");
			Assert.IsFalse(universe.TryGetRelation(source, "extra", out _),
				"The post-save relation is rolled back");
			Assert.IsTrue(universe.TryResolveRelation(
				source, "targets", PresentationDomain, out _),
				"The cross-domain relation resolves through the restored memberships");
			Assert.AreEqual(1, universe.RelationsTo(target).Count(),
				"The mirrored received index is reconstructed from the captured edges");
			Assert.IsFalse(universe.IsCanonicalAlive(extra),
				"The entity spawned after the save is removed by the restore");

			store.Capture(1);
			store.TryGet(1, out var recaptured);
			Assert.IsTrue(captured.StateEquals(recaptured),
				"The restored universe equals the captured snapshot in every declared value, " +
					"including the relation edges");
		}

		[Test]
		public void Persistence_RelationsAbsentCollection_Rejected_NoWrites()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var source, out _);
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var target, out _);
			universe.TryResolveLive(source, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });
			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);

			// A record whose declared relation collection is absent (forged or
			// truncated) is rejected by the structural gate before any write —
			// the same defense every other declared collection carries.
			var forged = Tamper(payload, record => record.Relations = null);

			Assert.IsFalse(persistence.Load(forged),
				"A record without the declared relation collection is rejected");
			Assert.AreEqual(7, ReadHealth(universe, source), "The rejected load writes nothing");
			Assert.IsTrue(universe.TryGetRelation(source, "targets", out _),
				"The live relation state is untouched by the rejected load");
		}

		[Test]
		public void Persistence_RelationStructurallyInvalid_Rejected_NoWrites()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var source, out _);
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var target, out _);
			universe.TryResolveLive(source, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new PersistenceHealth { Value = 7 });
			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);

			// A relation edge naming a foreign universe is rejected by the
			// restore-plan validation before any write.
			var foreign = Tamper(payload, record =>
				record.Relations[0].SourceUniverseId = ProofUniverseId + 1);

			Assert.IsFalse(persistence.Load(foreign),
				"A relation edge with a foreign-universe endpoint is rejected");
			Assert.AreEqual(7, ReadHealth(universe, source), "The rejected load writes nothing");

			// Two edges under one source key are rejected: the graph stores one
			// target per key, so a duplicated edge set is not restorable state.
			var duplicated = Tamper(payload, record =>
			{
				record.Relations = new[]
				{
					new PersistedRelationEdge
					{
						SourceId = record.Relations[0].SourceId,
						SourceGeneration = record.Relations[0].SourceGeneration,
						SourceUniverseId = record.Relations[0].SourceUniverseId,
						Key = record.Relations[0].Key,
						TargetId = record.Relations[0].TargetId,
						TargetGeneration = record.Relations[0].TargetGeneration,
						TargetUniverseId = record.Relations[0].TargetUniverseId
					},
					new PersistedRelationEdge
					{
						SourceId = record.Relations[0].SourceId,
						SourceGeneration = record.Relations[0].SourceGeneration,
						SourceUniverseId = record.Relations[0].SourceUniverseId,
						Key = record.Relations[0].Key,
						TargetId = 999,
						TargetGeneration = 0,
						TargetUniverseId = ProofUniverseId
					}
				};
			});

			Assert.IsFalse(persistence.Load(duplicated),
				"A duplicated (source, key) relation edge is rejected");
			Assert.AreEqual(7, ReadHealth(universe, source), "The rejected load writes nothing");
			Assert.IsTrue(universe.TryGetRelation(source, "targets", out _),
				"The live relation state is untouched by the rejected loads");
		}

		[Test]
		public void Persistence_KeepStaleRelation_RoundTrips_Verbatim()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var source, out _);
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var target, out _);

			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));
			Assert.IsTrue(universe.TryDespawnCanonical(target));

			var store = new UniverseSnapshotStore(universe);
			var persistence = new UniverseSnapshotPersistence(store, CreateResolver());
			var payload = persistence.Save(1);
			store.TryGet(1, out var captured);

			Assert.AreEqual(1, captured.Relations.Length,
				"The keep-stale edge is persisted declared state");

			Assert.IsTrue(persistence.Load(payload));

			Assert.IsTrue(universe.TryGetRelation(source, "targets", out var stored));
			Assert.AreEqual(target, stored, "The stale edge round-trips verbatim");
			Assert.IsFalse(
				universe.TryResolveRelation(source, "targets", SimulationDomain, out _),
				"Resolution fails honestly against the restored state");
			Assert.IsFalse(universe.IsCanonicalAlive(target),
				"The retired endpoint stays retired after the restore");
		}
	}
}