using System;
using System.Collections.Generic;

using NUnit.Framework;

using Arch.Core;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Snapshots;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>Simulation-domain struct component for the universe snapshot proof.</summary>
	public struct UniverseSnapHealth
	{
		public int Value;
	}

	/// <summary>Simulation-domain struct component for the replay input stream.</summary>
	public struct UniverseSnapVelocity
	{
		public float X;
		public float Y;
	}

	/// <summary>Presentation-domain struct component for the captured domain state.</summary>
	public struct UniverseSnapTransform
	{
		public float X;
		public float Y;
	}

	/// <summary>One-shot marker applied by the replay input application.</summary>
	public struct UniverseSnapProcessed
	{
		public int Tick;
	}

	/// <summary>Reference-type component isolated by a registered copy translator.</summary>
	public class UniverseSnapBag
	{
		public int Value;
	}

	/// <summary>Reference-type component declared immutable/shareable.</summary>
	public class UniverseSnapSharedBag
	{
		public int Value;
	}

	/// <summary>Reference-type component with no declared copy policy (capture rejects it).</summary>
	public class UniverseSnapRefTag
	{
		public int Value;
	}

	/// <summary>Native state for the universe snapshot probe manager.</summary>
	public class UniverseSnapProbeNative
	{
		public readonly Dictionary<Type, object> Components = new Dictionary<Type, object>();
		public bool Alive = true;
	}

	/// <summary>
	/// Full-facet probe descriptor for the universe snapshot restore-honesty
	/// tests, with a switch that forces component-write failures.
	/// </summary>
	public class UniverseSnapProbeDescriptor : AEntityDescriptor, IEntityWithComponents, IDebuggableEntityDescriptor
	{
		private UniverseSnapProbeNative _native;

		public bool FailWrites;

		public void Bind(UniverseSnapProbeNative native) => _native = native;

		public override bool IsAlive => _native != null && _native.Alive;

		public override object EntityObject => _native;

		public bool HasComponents => _native != null && _native.Components.Count > 0;

		public bool HasComponent<TComponent>() => HasComponent(typeof(TComponent));

		public bool HasComponent(Type componentType) =>
			_native != null && _native.Components.ContainsKey(componentType);

		public bool TryGetComponent<TComponent>(out TComponent component)
		{
			if (HasComponent(typeof(TComponent)))
			{
				component = (TComponent)_native.Components[typeof(TComponent)];
				return true;
			}

			component = default;
			return false;
		}

		public bool TryGetComponent(Type componentType, out object component)
		{
			component = null;
			if (!HasComponent(componentType))
				return false;

			component = _native.Components[componentType];
			return true;
		}

		public bool TryAddComponent<TComponent>(TComponent component) =>
			TryAddComponent(typeof(TComponent), component);

		public bool TryAddComponent(Type componentType, object component)
		{
			if (FailWrites || _native == null || _native.Components.ContainsKey(componentType))
				return false;

			_native.Components[componentType] = component;
			return true;
		}

		public bool TryRemoveComponent<TComponent>() => TryRemoveComponent(typeof(TComponent));

		public bool TryRemoveComponent(Type componentType)
		{
			if (FailWrites || _native == null)
				return false;

			return _native.Components.Remove(componentType);
		}

		public bool TryReplaceComponent<TComponent>(TComponent component) =>
			TryReplaceComponent(typeof(TComponent), component);

		public bool TryReplaceComponent(Type componentType, object component)
		{
			if (FailWrites || _native == null || !_native.Components.ContainsKey(componentType))
				return false;

			_native.Components[componentType] = component;
			return true;
		}

		public IEnumerable<Type> AllComponentTypes =>
			_native == null
				? Array.Empty<Type>()
				: new List<Type>(_native.Components.Keys);

		public IEnumerable<object> AllComponents =>
			_native == null
				? Array.Empty<object>()
				: new List<object>(_native.Components.Values);
	}

	/// <summary>
	/// Probe manager for the universe snapshot restore-honesty tests:
	/// configurable native-creation failure for the respawn-failure case.
	/// </summary>
	public class UniverseSnapProbeManager : AEntityManager
	{
		public bool FailNextNativeCreation;

		public UniverseSnapProbeManager(int worldId = 0) : base(worldId)
		{
		}

		protected override bool TryCreateNativeEntity(
			SpawnContext context,
			out object nativeEntity,
			out string reason)
		{
			if (FailNextNativeCreation)
			{
				FailNextNativeCreation = false;
				nativeEntity = null;
				reason = "Forced creation failure";
				return false;
			}

			nativeEntity = new UniverseSnapProbeNative();
			reason = null;
			return true;
		}

		protected override void DestroyNativeEntity(object nativeEntity)
		{
			((UniverseSnapProbeNative)nativeEntity).Alive = false;
		}

		protected override bool QueryIsAlive(object nativeEntity) =>
			((UniverseSnapProbeNative)nativeEntity).Alive;

		protected override AEntityDescriptor CreateDescriptor(SpawnContext context)
		{
			var descriptor = new UniverseSnapProbeDescriptor();
			descriptor.Bind((UniverseSnapProbeNative)context.NativeEntity);
			return descriptor;
		}
	}

	/// <summary>
	/// Universe snapshot capture/restore/replay proof over two real Arch
	/// backend managers (two separate Arch worlds) plus a probe manager with a
	/// forced-write switch for the restore-honesty cases. Enumerated state
	/// space: capture barrier (drained queue / pending commands / Creating /
	/// Detaching / disposed), domain state (registered with matching world /
	/// mutated / natively dead domain entity / registered after capture),
	/// membership state (captured-exact / attached-after / detached-after /
	/// stale-token / captured-token / newer-token completions), slot
	/// generations (recycled live replacement / deterministic allocator after
	/// restore), command-queue state (drained at capture / cleared at
	/// restore), projection state (none / registered and synced / orphaned
	/// authority / projected definition), schema version and universe id
	/// match/mismatch, eviction and prune (snapshot and input history),
	/// restore success / validation-phase failure / partial write failure /
	/// respawn failure, copy policy (translator isolation / shareable /
	/// undeclared rejection), replay contract (half-open interval / empty
	/// interval / target-before-source / empty history / control-vs-replay /
	/// one-shot effect-once / record-before-capture), repeated same-tick
	/// restore, and disposal during/after restore.
	/// </summary>
	public class EntityUniverseSnapshotTests
	{
		private const int SimulationDomain = 1;

		private const int PresentationDomain = 2;

		private const int ProofUniverseId = 1;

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
			return universe;
		}

		private static int ReadHealth(EntityUniverse universe, UniverseEntityRef entity)
		{
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			return ComponentsOf(descriptor).TryGetComponent<UniverseSnapHealth>(out var health)
				? health.Value
				: -1;
		}

		/// <summary>
		/// Deterministic replay logic over one universe: the input application
		/// writes the payload into the entity's velocity X, the fixed graph
		/// increments the entity's velocity Y by one per step (state-based, so
		/// a restore rolls it back exactly), and every applied input is logged
		/// for the interval assertions.
		/// </summary>
		private static (
			Action<uint, int> applyInput,
			Action<System.Threading.CancellationToken> fixedTickGraph,
			List<(uint tick, int payload)> log)
			CreateReplayLogic(EntityUniverse universe, UniverseEntityRef entity)
		{
			var log = new List<(uint tick, int payload)>();

			Action<uint, int> applyInput = (tick, payload) =>
			{
				log.Add((tick, payload));

				if (!universe.TryResolveLive(entity, SimulationDomain, out var descriptor))
					return;

				var components = ComponentsOf(descriptor);
				var velocity = components.HasComponent<UniverseSnapVelocity>()
					? components.TryGetComponent<UniverseSnapVelocity>(out var existing) ? existing : default
					: default;

				velocity.X = payload;

				if (components.HasComponent<UniverseSnapVelocity>())
					components.TryReplaceComponent(typeof(UniverseSnapVelocity), velocity);
				else
					components.TryAddComponent(typeof(UniverseSnapVelocity), velocity);
			};

			Action<System.Threading.CancellationToken> fixedTickGraph = _ =>
			{
				if (!universe.TryResolveLive(entity, SimulationDomain, out var descriptor))
					return;

				var components = ComponentsOf(descriptor);
				if (!components.TryGetComponent<UniverseSnapVelocity>(out var velocity))
					return;

				velocity.Y += 1f;
				components.TryReplaceComponent(typeof(UniverseSnapVelocity), velocity);
			};

			return (applyInput, fixedTickGraph, log);
		}

		// ------------------------------------------------------------------
		// Acceptance test 1: capture two worlds at one tick, mutate both,
		// restore, and compare every declared value and mapping.
		// ------------------------------------------------------------------

		[Test]
		public void SnapshotCapture_MutateBothDomains_Restore_CompareEveryDeclaredValue()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TryRegisterComponentOwnership(typeof(UniverseSnapHealth), SimulationDomain);
			universe.TryRegisterComponentOwnership(typeof(UniverseSnapTransform), PresentationDomain);
			universe.TryRegisterProjectedComponent(typeof(UniverseSnapHealth), SimulationDomain, PresentationDomain);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);

			universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor);
			ComponentsOf(simDescriptor).TryAddComponent(new UniverseSnapHealth { Value = 7 });
			ComponentsOf(simDescriptor).TryAddComponent(new UniverseSnapVelocity { X = 1f, Y = 1f });

			universe.TryResolveLive(entity, PresentationDomain, out var presentationDescriptor);
			ComponentsOf(presentationDescriptor).TryAddComponent(new UniverseSnapTransform { X = 1f, Y = 2f });

			var bridge = new WorldBridge(simulation, presentation, new[] { typeof(UniverseSnapVelocity) });
			Assert.IsTrue(universe.TryRegisterProjection(bridge, SimulationDomain));
			bridge.Sync();
			Assert.IsTrue(universe.TryResolveProjection(entity, out var projection));

			var store = new UniverseSnapshotStore(universe);
			store.Capture(5);
			Assert.IsTrue(store.TryGet(5, out var captured));

			Assert.AreEqual(1, captured.CanonicalEntities.Length);
			Assert.AreEqual(2, captured.Domains.Length);
			Assert.AreEqual(SimulationDomain, captured.Domains[0].DomainId);
			Assert.AreEqual(PresentationDomain, captured.Domains[1].DomainId);
			Assert.AreEqual(2, captured.ComponentOwnerships.Length);
			Assert.AreEqual(1, captured.ProjectedComponents.Length);
			Assert.AreEqual(1, captured.RegisteredBridgeSourceDomains.Length);

			universe.TryGetMembership(entity, PresentationDomain, out var capturedMembership);
			long capturedToken = capturedMembership.OperationToken;

			// Mutate both domains and the canonical mappings.
			ComponentsOf(simDescriptor).TryReplaceComponent(new UniverseSnapHealth { Value = 42 });
			ComponentsOf(presentationDescriptor).TryReplaceComponent(new UniverseSnapTransform { X = 9f, Y = 2f });
			Assert.IsTrue(universe.TryDetachDomain(entity, PresentationDomain));
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var extra, out _);

			Assert.IsTrue(store.Restore(5));

			Assert.AreEqual(7, ReadHealth(universe, entity),
				"The simulation domain value is restored to the captured state");
			universe.TryResolveLive(entity, PresentationDomain, out var restoredPresentation);
			ComponentsOf(restoredPresentation).TryGetComponent<UniverseSnapTransform>(out var restoredTransform);
			Assert.AreEqual(1f, restoredTransform.X,
				"The presentation domain value is restored to the captured state");

			Assert.IsTrue(universe.TryGetMembership(entity, PresentationDomain, out var restoredMembership));
			Assert.AreEqual(capturedToken, restoredMembership.OperationToken,
				"The membership is restored with its captured operation token");
			Assert.IsFalse(universe.IsCanonicalAlive(extra),
				"The canonical entity spawned after capture is removed by the restore");
			Assert.IsTrue(universe.IsCanonicalAlive(entity));

			// Re-capture and compare the complete declared state.
			store.Capture(5);
			Assert.IsTrue(store.TryGet(5, out var recaptured));
			Assert.IsTrue(captured.StateEquals(recaptured),
				"The restored universe must equal the captured snapshot in every declared value and mapping");
		}

		// ------------------------------------------------------------------
		// Acceptance test 2: restore an entity with different domain
		// memberships from the current state.
		// ------------------------------------------------------------------

		[Test]
		public void Restore_ReplacesDifferentDomainMemberships_WithTheCapturedSet()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var simOnly, out _);
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var both, out _);
			universe.TryAttachDomain(both, PresentationDomain);

			universe.TryGetMembership(both, PresentationDomain, out var capturedMembership);

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);

			// Diverge: attach the sim-only entity, detach the other's secondary.
			Assert.IsTrue(universe.TryAttachDomain(simOnly, PresentationDomain));
			Assert.IsTrue(universe.TryDetachDomain(both, PresentationDomain));

			Assert.IsTrue(store.Restore(1));

			Assert.IsFalse(universe.TryGetMembership(simOnly, PresentationDomain, out _),
				"The membership attached after capture is removed by the restore");
			Assert.IsTrue(universe.TryGetMembership(both, PresentationDomain, out var restoredMembership));
			Assert.AreEqual(capturedMembership, restoredMembership,
				"The detached membership is restored exactly, with its captured token");
			Assert.IsTrue(universe.TryResolveLive(both, PresentationDomain, out _));
		}

		// ------------------------------------------------------------------
		// Acceptance test 3: replay against an uninterrupted control and
		// compare complete declared state (universe-level StateEquals).
		// ------------------------------------------------------------------

		[Test]
		public void ReplayAgainstControl_EndStateEquality_CompleteDeclaredState()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TryRegisterComponentOwnership(typeof(UniverseSnapHealth), SimulationDomain);
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new UniverseSnapHealth { Value = 1 });

			var logic = CreateReplayLogic(universe, entity);
			var history = new TickHistoryRing<int>(capacity: 64);
			var store = new UniverseSnapshotStore(universe);
			var driver = new UniverseResimulationDriver<int>(
				store, history, logic.applyInput, logic.fixedTickGraph);

			// Uninterrupted control run: ticks 0..5, one input and one graph
			// step per tick.
			for (uint tick = 0; tick < 6; tick++)
			{
				logic.applyInput(tick, (int)tick + 1);
				logic.fixedTickGraph(default);
				driver.RecordTick(tick, (int)tick + 1);
			}

			Assert.IsTrue(store.TryGet(5, out var controlSnapshot));

			// Diverge after the control run: change a value, drop the secondary
			// membership, and spawn an extra entity.
			ComponentsOf(descriptor).TryReplaceComponent(new UniverseSnapHealth { Value = 99 });
			universe.TryDetachDomain(entity, PresentationDomain);
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var extra, out _);

			logic.log.Clear();

			// Roll back to end-of-tick 2 and replay the recorded stream (2, 5].
			Assert.IsTrue(driver.Resimulate(fromTick: 2, toTick: 5));

			Assert.AreEqual(3, logic.log.Count, "Only ticks 3..5 are replayed");
			Assert.AreEqual(1, ReadHealth(universe, entity), "The divergence is rolled back");
			Assert.IsTrue(universe.TryGetMembership(entity, PresentationDomain, out _),
				"The dropped secondary membership is restored by the replay");
			Assert.IsFalse(universe.IsCanonicalAlive(extra),
				"The entity spawned after the snapshot is removed by the replay");

			store.Capture(5);
			Assert.IsTrue(store.TryGet(5, out var replaySnapshot));

			Assert.IsTrue(controlSnapshot.StateEquals(replaySnapshot),
				"Control and replayed runs must end with equal complete declared state");
		}

		// ------------------------------------------------------------------
		// Acceptance test 4: restore failure never reports success; the
		// recovery state is defined (a later successful restore reconciles).
		// ------------------------------------------------------------------

		[Test]
		public void RestoreFailure_NeverReportsSuccess_LaterRestoreRecovers()
		{
			using var simulation = new UniverseSnapProbeManager(worldId: 0);
			using var presentation = new UniverseSnapProbeManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);
			universe.TryRegisterComponentOwnership(typeof(UniverseSnapHealth), SimulationDomain);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new UniverseSnapHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);
			store.TryGet(1, out var snapshot);

			// Diverge, then reject the restore at the validation phase: nothing
			// is written.
			ComponentsOf(descriptor).TryReplaceComponent(new UniverseSnapHealth { Value = 99 });
			snapshot.SchemaVersion = 99;
			Assert.IsFalse(store.Restore(1), "A schema-version mismatch must never report success");
			Assert.AreEqual(99, ReadHealth(universe, entity),
				"A validation-phase failure writes nothing");
			snapshot.SchemaVersion = UniverseSnapshotStore.CurrentSchemaVersion;

			// A component-write failure during the reconcile must not be
			// presented as success.
			((UniverseSnapProbeDescriptor)descriptor).FailWrites = true;
			Assert.IsFalse(store.Restore(1),
				"A failed component write must never report success");

			// The defined recovery: a later successful restore fully
			// reconciles the universe.
			((UniverseSnapProbeDescriptor)descriptor).FailWrites = false;
			Assert.IsTrue(store.Restore(1), "The recovery restore must succeed");
			Assert.AreEqual(7, ReadHealth(universe, entity),
				"The recovery restore reconciles the component state exactly");
		}

		// ------------------------------------------------------------------
		// Acceptance test 5: reference-type state is isolated at universe
		// level (the single-manager copy policy composes).
		// ------------------------------------------------------------------

		[Test]
		public void ReferenceTypeState_IsolatedAtUniverseLevel()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor);
			var liveBag = new UniverseSnapBag { Value = 5 };
			ComponentsOf(simDescriptor).TryAddComponent(typeof(UniverseSnapBag), liveBag);
			EntityRef simRef = simDescriptor.Ref;

			var store = new UniverseSnapshotStore(universe);
			store.RegisterCopyTranslator(SimulationDomain, typeof(UniverseSnapBag),
				value => new UniverseSnapBag { Value = ((UniverseSnapBag)value).Value });

			store.Capture(1);
			Assert.IsTrue(store.TryGet(1, out var captured));

			Assert.IsTrue(store.Restore(1));

			// The restored live value is an isolated copy: mutating it never
			// touches the stored snapshot value.
			universe.TryResolveLive(entity, SimulationDomain, out var restoredDescriptor);
			ComponentsOf(restoredDescriptor).TryGetComponent(typeof(UniverseSnapBag), out var restoredValue);
			Assert.IsInstanceOf<UniverseSnapBag>(restoredValue);
			Assert.AreEqual(5, ((UniverseSnapBag)restoredValue).Value);
			((UniverseSnapBag)restoredValue).Value = 99;

			captured.Domains[0].World.TryGetEntity(simRef, out var entitySnapshot);
			UniverseSnapBag storedBag = null;
			foreach (var component in entitySnapshot.Components)
				if (component.Type == typeof(UniverseSnapBag))
					storedBag = (UniverseSnapBag)component.Value;

			Assert.IsInstanceOf<UniverseSnapBag>(storedBag);
			Assert.AreEqual(5, storedBag.Value,
				"The stored snapshot value is isolated from the live restored value");

			// An undeclared reference type is rejected at capture: the throw
			// happens before the snapshot is stored.
			universe.TryAttachDomain(entity, PresentationDomain);
			universe.TryResolveLive(entity, PresentationDomain, out var presentationDescriptor);
			ComponentsOf(presentationDescriptor).TryAddComponent(
				typeof(UniverseSnapRefTag), new UniverseSnapRefTag { Value = 1 });

			Assert.Throws<InvalidOperationException>(() => store.Capture(2));
			Assert.IsFalse(store.TryGet(2, out _),
				"A rejected capture never lands in the ring");
		}

		// ------------------------------------------------------------------
		// Acceptance test 6: one-shot effects are not duplicated during
		// replay (input application is deterministic and never re-applied
		// outside the declared interval).
		// ------------------------------------------------------------------

		[Test]
		public void Replay_AppliesEachInputExactlyOnce_OneShotEffectsNotDuplicated()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			var log = new List<(uint tick, int payload)>();
			Action<uint, int> applyInput = (tick, payload) =>
			{
				log.Add((tick, payload));

				if (!universe.TryResolveLive(entity, SimulationDomain, out var descriptor))
					return;

				var components = ComponentsOf(descriptor);

				// One-shot effect: the marker component is added only when
				// absent, so a re-applied input could never duplicate it.
				if (!components.HasComponent<UniverseSnapProcessed>())
				{
					components.TryAddComponent(
						typeof(UniverseSnapProcessed),
						new UniverseSnapProcessed { Tick = (int)tick });
				}
			};

			Action<System.Threading.CancellationToken> fixedTickGraph = _ => { };

			var history = new TickHistoryRing<int>(capacity: 64);
			var store = new UniverseSnapshotStore(universe);
			var driver = new UniverseResimulationDriver<int>(store, history, applyInput, fixedTickGraph);

			for (uint tick = 0; tick < 6; tick++)
			{
				applyInput(tick, (int)tick + 1);
				driver.RecordTick(tick, (int)tick + 1);
			}

			var controlLog = new List<(uint tick, int payload)>(log);
			log.Clear();

			Assert.IsTrue(driver.Resimulate(fromTick: 2, toTick: 5));

			Assert.AreEqual(3, log.Count, "Only the half-open interval (2, 5] is replayed");
			Assert.AreEqual((3u, 4), log[0], "The input at the snapshot tick is not re-applied");
			Assert.AreEqual((4u, 5), log[1]);
			Assert.AreEqual((5u, 6), log[2]);

			for (int i = 3; i < controlLog.Count; i++)
			{
				Assert.AreEqual(controlLog[i], log[i - 3],
					"Each replayed input is applied exactly once, in record order");
			}

			// The one-shot marker survived the restore exactly once.
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			var components = ComponentsOf(descriptor);
			Assert.IsTrue(components.HasComponent<UniverseSnapProcessed>());
			Assert.IsTrue(components.TryGetComponent<UniverseSnapProcessed>(out var processed));
			Assert.AreEqual(0, processed.Tick, "The one-shot effect ran once, at the first input");
		}

		// ------------------------------------------------------------------
		// Acceptance test 7: snapshot schema/version mismatch is rejected.
		// ------------------------------------------------------------------

		[Test]
		public void SchemaVersionMismatch_IsRejectedWithoutWrites()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new UniverseSnapHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);
			store.TryGet(1, out var snapshot);
			Assert.AreEqual(UniverseSnapshotStore.CurrentSchemaVersion, snapshot.SchemaVersion);

			ComponentsOf(descriptor).TryReplaceComponent(new UniverseSnapHealth { Value = 99 });

			snapshot.SchemaVersion = UniverseSnapshotStore.CurrentSchemaVersion + 1;
			Assert.IsFalse(store.Restore(1), "A version mismatch must be rejected");
			Assert.AreEqual(99, ReadHealth(universe, entity), "The rejected restore writes nothing");

			snapshot.SchemaVersion = UniverseSnapshotStore.CurrentSchemaVersion;
			Assert.IsTrue(store.Restore(1));
			Assert.AreEqual(7, ReadHealth(universe, entity));
		}

		// ------------------------------------------------------------------
		// Acceptance test 8: history eviction has explicit behavior —
		// restore-from-evicted fails honestly; replay over evicted input
		// history fails honestly.
		// ------------------------------------------------------------------

		[Test]
		public void EvictionAndPrune_RestoreAndReplayFailHonestly()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			var store = new UniverseSnapshotStore(universe, capacity: 2);
			store.Capture(1);
			store.Capture(2);
			store.Capture(3);

			Assert.AreEqual(2u, store.OldestTick, "Tick 1 was evicted by the capacity");
			Assert.IsFalse(store.Restore(1), "Restore from an evicted tick fails honestly");
			Assert.IsTrue(store.Restore(3));

			store.Prune(3);
			Assert.AreEqual(3u, store.OldestTick);
			Assert.IsFalse(store.Restore(2), "Restore from a pruned tick fails honestly");
			Assert.IsTrue(store.Restore(3));

			// Input-history eviction: the replay window must not silently
			// shorten.
			var logic = CreateReplayLogic(universe, entity);
			var history = new TickHistoryRing<int>(capacity: 2);
			var driver = new UniverseResimulationDriver<int>(store, history,
				logic.applyInput, logic.fixedTickGraph);

			for (uint tick = 0; tick < 5; tick++)
			{
				history.Record(tick, (int)tick + 1);
				store.Capture(tick);
			}

			logic.log.Clear();
			Assert.IsFalse(driver.Resimulate(fromTick: 1, toTick: 4),
				"Replay over evicted input history fails honestly");
			Assert.AreEqual(0, logic.log.Count, "A failed replay applies nothing");
		}

		// ------------------------------------------------------------------
		// Adversarial: capture barrier.
		// ------------------------------------------------------------------

		[Test]
		public void Capture_WithPendingStructuralCommands_Throws()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			var store = new UniverseSnapshotStore(universe);
			universe.QueueSpawn(new SpawnRequest(), SimulationDomain);

			Assert.Throws<InvalidOperationException>(() => store.Capture(1));
			Assert.IsFalse(store.TryGet(1, out _), "A rejected capture never lands in the ring");

			universe.DrainStructuralCommands();
			store.Capture(1);
			Assert.IsTrue(store.TryGet(1, out _));
		}

		[Test]
		public void Capture_WithCreatingMembership_Throws()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			var store = new UniverseSnapshotStore(universe);
			Assert.IsTrue(universe.TryBeginDeferredAttach(entity, PresentationDomain, out var token));

			Assert.Throws<InvalidOperationException>(() => store.Capture(1));
			Assert.IsFalse(store.TryGet(1, out _));

			Assert.IsTrue(universe.TryCompleteDeferredAttach(entity, PresentationDomain, token));
			store.Capture(1);
			Assert.IsTrue(store.TryGet(1, out _));
		}

		[Test]
		public void Capture_WithDetachingMembership_Throws()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);

			var store = new UniverseSnapshotStore(universe);
			Assert.IsTrue(universe.TryBeginDeferredDetach(entity, PresentationDomain));

			Assert.Throws<InvalidOperationException>(() => store.Capture(1));
			Assert.IsFalse(store.TryGet(1, out _));

			universe.TryGetMembership(entity, PresentationDomain, out var detachingMembership);
			Assert.IsTrue(universe.TryCompleteDeferredDetach(
				entity, PresentationDomain, detachingMembership.OperationToken));
			store.Capture(1);
			Assert.IsTrue(store.TryGet(1, out _));
		}

		[Test]
		public void Capture_AfterDispose_Throws()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			var store = new UniverseSnapshotStore(universe);
			universe.Dispose();

			Assert.Throws<InvalidOperationException>(() => store.Capture(1));
		}

		[Test]
		public void Restore_AfterDispose_ReturnsFalse_RingDataRemainsQueryable()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);

			universe.Dispose();

			Assert.IsFalse(store.Restore(1), "Restore is refused after disposal");
			Assert.IsFalse(universe.IsCanonicalAlive(entity));
			Assert.IsTrue(store.TryGet(1, out _),
				"Retained ring data is caller-held and remains queryable after disposal");
		}

		// ------------------------------------------------------------------
		// Adversarial: slot generations and the allocator.
		// ------------------------------------------------------------------

		[Test]
		public void Restore_IntoUniverseWithLiveDifferentGenerationEntities_RestoresCapturedAllocator()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var original, out _);

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);

			// Retire the captured slot and recycle it: a live entity with a
			// different generation now occupies the canonical slot.
			Assert.IsTrue(universe.TryDespawnCanonical(original));
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var replacement, out _);
			Assert.AreEqual(original.Id, replacement.Id);
			Assert.AreEqual(original.Generation + 1, replacement.Generation);
			Assert.IsTrue(universe.IsCanonicalAlive(replacement));

			Assert.IsTrue(store.Restore(1));

			Assert.IsTrue(universe.IsCanonicalAlive(original),
				"The captured canonical entity is restored under its original generation");
			Assert.IsFalse(universe.IsCanonicalAlive(replacement),
				"The recycled replacement spawned after capture is removed");
			Assert.IsTrue(universe.TryResolveLive(original, SimulationDomain, out var restored));
			Assert.AreEqual(original.Generation, restored.Ref.Generation);

			// The allocator state is the captured state: the next canonical
			// allocation is deterministic.
			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var next, out _);
			Assert.AreEqual(1, next.Id, "The restored allocator hands out the captured next id");
		}

		// ------------------------------------------------------------------
		// Adversarial: membership tokens after restore.
		// ------------------------------------------------------------------

		[Test]
		public void Restore_ThenStaleMembershipTokenCompletion_IsRejected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);
			universe.TryGetMembership(entity, PresentationDomain, out var capturedMembership);
			long capturedToken = capturedMembership.OperationToken;

			// Post-capture churn replaces the membership with a newer token.
			Assert.IsTrue(universe.TryDetachDomain(entity, PresentationDomain));
			Assert.IsTrue(universe.TryAttachDomain(entity, PresentationDomain));
			universe.TryGetMembership(entity, PresentationDomain, out var newerMembership);
			long newerToken = newerMembership.OperationToken;
			Assert.AreNotEqual(capturedToken, newerToken);

			Assert.IsTrue(store.Restore(1));

			universe.TryGetMembership(entity, PresentationDomain, out var restoredMembership);
			Assert.AreEqual(capturedToken, restoredMembership.OperationToken);

			// A delayed completion carrying the post-capture token is rejected:
			// the restored membership carries the captured token.
			Assert.IsFalse(universe.TryCompleteDeferredDetach(entity, PresentationDomain, newerToken));
			Assert.IsFalse(universe.TryCompleteDeferredAttach(entity, PresentationDomain, newerToken));
			Assert.IsTrue(universe.TryResolveLive(entity, PresentationDomain, out _));
		}

		[Test]
		public void Restore_ThenCompletionWithCapturedToken_IsIdempotentSuccess()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);
			universe.TryGetMembership(entity, PresentationDomain, out var capturedMembership);

			Assert.IsTrue(store.Restore(1));

			// A duplicate completion carrying the captured token against the
			// restored Active membership is the documented idempotent success.
			Assert.IsTrue(universe.TryCompleteDeferredAttach(
				entity, PresentationDomain, capturedMembership.OperationToken));

			universe.TryGetMembership(entity, PresentationDomain, out var membership);
			Assert.AreEqual(capturedMembership.OperationToken, membership.OperationToken);
			Assert.IsTrue(universe.TryResolveLive(entity, PresentationDomain, out _));
		}

		// ------------------------------------------------------------------
		// Adversarial: foreign universe and repeated restores.
		// ------------------------------------------------------------------

		[Test]
		public void Restore_ForeignUniverseSnapshot_IsRejected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new UniverseSnapHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);
			store.TryGet(1, out var snapshot);

			ComponentsOf(descriptor).TryReplaceComponent(new UniverseSnapHealth { Value = 99 });

			snapshot.UniverseId = ProofUniverseId + 1;
			Assert.IsFalse(store.Restore(1), "A snapshot from another universe is rejected");
			Assert.AreEqual(99, ReadHealth(universe, entity), "The rejected restore writes nothing");

			snapshot.UniverseId = ProofUniverseId;
			Assert.IsTrue(store.Restore(1));
			Assert.AreEqual(7, ReadHealth(universe, entity));
		}

		[Test]
		public void Restore_RepeatedSameTick_IsIdempotentRebuild()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new UniverseSnapHealth { Value = 7 });

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);

			Assert.IsTrue(store.Restore(1));

			ComponentsOf(descriptor).TryReplaceComponent(new UniverseSnapHealth { Value = 99 });

			Assert.IsTrue(store.Restore(1), "Restoring the active tick is a documented rebuild");
			Assert.AreEqual(7, ReadHealth(universe, entity));
			Assert.IsTrue(store.Restore(1), "A repeated restore of the same tick stays honest");
			Assert.AreEqual(7, ReadHealth(universe, entity));
		}

		[Test]
		public void Restore_ClearsStructuralCommandQueue()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);

			// The captured queue state is empty (the barrier requires a drained
			// queue); restore leaves no pending commands.
			universe.QueueSpawn(new SpawnRequest(), SimulationDomain);
			Assert.AreEqual(1, universe.PendingStructuralCommands);

			Assert.IsTrue(store.Restore(1));
			Assert.AreEqual(0, universe.PendingStructuralCommands);
		}

		// ------------------------------------------------------------------
		// Adversarial: restore respawn failure is fatal and surfaces.
		// ------------------------------------------------------------------

		[Test]
		public void Restore_RespawnFailure_Throws()
		{
			using var simulation = new UniverseSnapProbeManager(worldId: 0);
			using var presentation = new UniverseSnapProbeManager(worldId: 1);
			using var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);

			// Natively destroy the domain entity behind the universe's back so
			// the restore must respawn it under the captured reference.
			Assert.IsTrue(simulation.TryDespawn(descriptor.Ref));
			simulation.FailNextNativeCreation = true;

			Assert.Throws<InvalidOperationException>(
				() => store.Restore(1),
				"A failed respawn is fatal to rollback correctness and must surface");
		}

		// ------------------------------------------------------------------
		// Adversarial: projection orphan handling at restore.
		// ------------------------------------------------------------------

		[Test]
		public void ProjectionOrphanAuthority_ResolveIsHonest_RestoreReconciles()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var bridge = new WorldBridge(simulation, presentation, new[] { typeof(UniverseSnapVelocity) });
			Assert.IsTrue(universe.TryRegisterProjection(bridge, SimulationDomain));

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var simDescriptor);
			ComponentsOf(simDescriptor).TryAddComponent(new UniverseSnapVelocity { X = 1f, Y = 1f });
			bridge.Sync();
			Assert.IsTrue(universe.TryResolveProjection(entity, out var projection));

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);

			// Natively destroy the authority behind the universe's back: the
			// membership stays Active but the resolver must never report the
			// orphaned projection as live (backend truth).
			Assert.IsTrue(simulation.TryDespawn(simDescriptor.Ref));
			Assert.IsFalse(universe.TryResolveProjection(entity, out _));

			Assert.IsTrue(store.Restore(1));

			// The restore respawns the authority under its captured reference;
			// the bridge mapping and the captured projection entity reconcile.
			Assert.IsTrue(universe.TryResolveProjection(entity, out var restoredProjection));
			Assert.AreEqual(projection, restoredProjection);
			Assert.IsTrue(presentation.HasEntity(restoredProjection));

			// A subsequent sync does not duplicate the projection.
			bridge.Sync();
			Assert.AreEqual(1, bridge.Projections.Count);
			Assert.IsTrue(universe.TryResolveProjection(entity, out _));
		}

		// ------------------------------------------------------------------
		// Adversarial: partial domain capture failure leaves the universe ring
		// unchanged.
		// ------------------------------------------------------------------

		[Test]
		public void Capture_UndeclaredReferenceTypeInSecondDomain_UniverseRingUnchanged()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryAttachDomain(entity, PresentationDomain);
			universe.TryResolveLive(entity, PresentationDomain, out var presentationDescriptor);
			ComponentsOf(presentationDescriptor).TryAddComponent(
				typeof(UniverseSnapRefTag), new UniverseSnapRefTag { Value = 1 });

			var store = new UniverseSnapshotStore(universe);

			// The first domain captures; the second domain's undeclared
			// reference type throws before the universe snapshot is stored.
			Assert.Throws<InvalidOperationException>(() => store.Capture(1));
			Assert.IsFalse(store.TryGet(1, out _),
				"The universe ring is unchanged when a domain capture fails");

			store.AllowSharedComponent(PresentationDomain, typeof(UniverseSnapRefTag));
			store.Capture(1);
			Assert.IsTrue(store.TryGet(1, out _));
		}

		// ------------------------------------------------------------------
		// Adversarial: shareable declarations share by design; translators
		// isolate.
		// ------------------------------------------------------------------

		[Test]
		public void ShareableComponent_SharedByDeclaration_TranslatorIsolates()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);

			var shared = new UniverseSnapSharedBag { Value = 3 };
			var isolated = new UniverseSnapBag { Value = 4 };
			ComponentsOf(descriptor).TryAddComponent(typeof(UniverseSnapSharedBag), shared);
			ComponentsOf(descriptor).TryAddComponent(typeof(UniverseSnapBag), isolated);
			EntityRef simRef = descriptor.Ref;

			var store = new UniverseSnapshotStore(universe);
			store.AllowSharedComponent(SimulationDomain, typeof(UniverseSnapSharedBag));
			store.RegisterCopyTranslator(SimulationDomain, typeof(UniverseSnapBag),
				value => new UniverseSnapBag { Value = ((UniverseSnapBag)value).Value });

			store.Capture(1);
			Assert.IsTrue(store.TryGet(1, out var captured));
			captured.Domains[0].World.TryGetEntity(simRef, out var entitySnapshot);

			UniverseSnapSharedBag capturedShared = null;
			UniverseSnapBag capturedIsolated = null;
			foreach (var component in entitySnapshot.Components)
			{
				if (component.Type == typeof(UniverseSnapSharedBag))
					capturedShared = (UniverseSnapSharedBag)component.Value;
				else if (component.Type == typeof(UniverseSnapBag))
					capturedIsolated = (UniverseSnapBag)component.Value;
			}

			Assert.AreSame(shared, capturedShared,
				"A shareable declaration captures by reference by design");
			Assert.AreNotSame(isolated, capturedIsolated,
				"A translator isolates the captured value");
			Assert.AreEqual(4, capturedIsolated.Value);
		}

		// ------------------------------------------------------------------
		// Adversarial: replay contract boundaries.
		// ------------------------------------------------------------------

		[Test]
		public void Resimulate_EmptyInterval_IsRestoreOnly()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			var logic = CreateReplayLogic(universe, entity);
			var history = new TickHistoryRing<int>(capacity: 64);
			var store = new UniverseSnapshotStore(universe);
			var driver = new UniverseResimulationDriver<int>(store, history,
				logic.applyInput, logic.fixedTickGraph);

			for (uint tick = 0; tick < 3; tick++)
			{
				logic.applyInput(tick, (int)tick + 1);
				logic.fixedTickGraph(default);
				driver.RecordTick(tick, (int)tick + 1);
			}

			logic.log.Clear();

			Assert.IsTrue(driver.Resimulate(fromTick: 2, toTick: 2));
			Assert.AreEqual(0, logic.log.Count, "An empty interval applies no inputs");

			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			Assert.IsTrue(ComponentsOf(descriptor).TryGetComponent<UniverseSnapVelocity>(out var velocity));
			Assert.AreEqual(3f, velocity.X, "The state is the end-of-tick-2 snapshot state");
			Assert.AreEqual(3f, velocity.Y);
		}

		[Test]
		public void Resimulate_TargetBeforeSource_Throws()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);

			var history = new TickHistoryRing<int>(capacity: 64);
			var driver = new UniverseResimulationDriver<int>(
				store, history, (_, __) => { }, _ => { });

			Assert.Throws<ArgumentException>(() => driver.Resimulate(fromTick: 3, toTick: 2));
		}

		[Test]
		public void Resimulate_EmptyInputHistoryOverNonEmptyInterval_FailsHonestly()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);

			var history = new TickHistoryRing<int>(capacity: 64);
			int applied = 0;
			var driver = new UniverseResimulationDriver<int>(
				store, history, (_, __) => applied++, _ => { });

			Assert.IsFalse(driver.Resimulate(fromTick: 1, toTick: 3),
				"Replay over an empty input history fails honestly");
			Assert.AreEqual(0, applied, "A failed replay applies nothing");
		}

		[Test]
		public void RecordTick_RecordsInputsBeforeCapture()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);
			universe.TryResolveLive(entity, SimulationDomain, out var descriptor);
			ComponentsOf(descriptor).TryAddComponent(new UniverseSnapHealth { Value = 42 });
			EntityRef simRef = descriptor.Ref;

			var store = new UniverseSnapshotStore(universe);
			var history = new TickHistoryRing<int>(capacity: 64);
			var driver = new UniverseResimulationDriver<int>(
				store, history, (_, __) => { }, _ => { });

			driver.RecordTick(1, 7);

			Assert.IsTrue(store.TryGet(1, out var snapshot));
			snapshot.Domains[0].World.TryGetEntity(simRef, out var entitySnapshot);

			bool found = false;
			foreach (var component in entitySnapshot.Components)
			{
				if (component.Type == typeof(UniverseSnapHealth))
				{
					found = true;
					Assert.AreEqual(42, ((UniverseSnapHealth)component.Value).Value,
						"The captured snapshot reflects the state at the call");
				}
			}

			Assert.IsTrue(found);
			Assert.Contains(7, new List<int>(history.Get(1)));
		}

		// ------------------------------------------------------------------
		// Adversarial: a domain registered after capture is outside the
		// restore plan.
		// ------------------------------------------------------------------

		[Test]
		public void DomainRegisteredAfterCapture_IsNotPartOfTheRestorePlan()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			universe.TrySpawnCanonical(new SpawnRequest(), SimulationDomain, out var entity, out _);

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);

			using var lateDomain = new ArchECSEntityManager(worldId: 2);
			universe.TryRegisterDomain(3, lateDomain);
			var lateEntity = lateDomain.Spawn(new SpawnRequest());

			Assert.IsTrue(store.Restore(1));

			Assert.IsTrue(lateDomain.HasEntity(lateEntity),
				"The post-capture domain is untouched by the restore");
			Assert.IsFalse(universe.TryGetMembership(entity, 3, out _),
				"The post-capture domain holds no captured membership");
		}
	}
}