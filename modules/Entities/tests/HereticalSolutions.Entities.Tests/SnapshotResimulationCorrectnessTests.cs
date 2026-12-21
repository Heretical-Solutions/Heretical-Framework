using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Snapshots;

namespace HereticalSolutions.Entities.Tests
{
    // ── Test-local backend for the snapshot/resimulation contract tests ──

    public class SnapshotProbeNative
    {
        public readonly Dictionary<Type, object> Components = new Dictionary<Type, object>();
        public bool Alive = true;
    }

    /// <summary>
    /// Full-facet probe descriptor (components + debuggable enumeration) with a
    /// switch that forces component-write failures for restore-honesty tests.
    /// </summary>
    public class SnapshotProbeDescriptor : AEntityDescriptor, IEntityWithComponents, IDebuggableEntityDescriptor
    {
        private SnapshotProbeNative _native;

        public bool FailWrites;

        public void Bind(SnapshotProbeNative native) => _native = native;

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
    /// Probe descriptor WITHOUT the debuggable enumeration facet: the declared
    /// capture-exclusion case.
    /// </summary>
    public class SnapshotProbeNonDebuggableDescriptor : AEntityDescriptor, IEntityWithComponents
    {
        private SnapshotProbeNative _native;

        public bool FailWrites;

        public void Bind(SnapshotProbeNative native) => _native = native;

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
    }

    /// <summary>
    /// Probe manager: configurable native-creation failure and a one-shot
    /// non-debuggable-descriptor switch for the exclusion tests.
    /// </summary>
    public class SnapshotProbeManager : AEntityManager
    {
        public bool FailNextNativeCreation;
        public bool NextSpawnNonDebuggable;
        public int DestroyedCount;

        public SnapshotProbeManager(int worldId = 0) : base(worldId) { }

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

            nativeEntity = new SnapshotProbeNative();
            reason = null;
            return true;
        }

        protected override void DestroyNativeEntity(object nativeEntity)
        {
            ((SnapshotProbeNative)nativeEntity).Alive = false;
            DestroyedCount++;
        }

        protected override bool QueryIsAlive(object nativeEntity) =>
            ((SnapshotProbeNative)nativeEntity).Alive;

        protected override AEntityDescriptor CreateDescriptor(SpawnContext context)
        {
            if (NextSpawnNonDebuggable)
            {
                NextSpawnNonDebuggable = false;
                var nonDebuggable = new SnapshotProbeNonDebuggableDescriptor();
                nonDebuggable.Bind((SnapshotProbeNative)context.NativeEntity);
                return nonDebuggable;
            }

            var descriptor = new SnapshotProbeDescriptor();
            descriptor.Bind((SnapshotProbeNative)context.NativeEntity);
            return descriptor;
        }
    }

    /// <summary>
    /// Snapshot/resimulation correctness: the declared contract of the
    /// snapshot store, the replay contract, restore honesty, the capture
    /// exclusion contract, the reference-type copy policy, metadata coverage
    /// (ownership restored; prototype link, scope, stasis, and view binding
    /// outside the contract), and honest failure for evicted history and late
    /// input. Enumerates the snapshot/replay state space: snapshot
    /// active/inactive/evicted, entities debuggable/non-debuggable, components
    /// value/reference-type, stasis live/dead, input history
    /// present/evicted/empty/late, restore success/partial-failure, and replay
    /// interval valid/empty/out-of-range/at the unsigned-tick boundary.
    /// </summary>
    public class SnapshotResimulationCorrectnessTests
    {
        private struct ProbeTag { public int Value; }
        private struct ProbePos { public float X; public float Y; }
        private class ProbeBag { public int Value; }

        private SnapshotProbeManager _manager;
        private SnapshotRingBuffer _store;
        private TickHistoryRing<int> _history;
        private ResimulationDriver<int> _driver;
        private SnapshotProbeDescriptor _descriptor;
        private EntityRef _entityRef;

        private readonly List<(uint Tick, int Input)> _applied = new List<(uint, int)>();
        private int _stepCount;

        private static SnapshotProbeManager NewManager() => new SnapshotProbeManager();

        private void SetupSim()
        {
            // Reset the shared bookkeeping fields explicitly: the runner may
            // reuse the fixture instance across test methods, and these two
            // fields are not reassigned below.
            _applied.Clear();
            _stepCount = 0;

            _manager = NewManager();
            _store = new SnapshotRingBuffer(_manager, capacity: 32);
            _history = new TickHistoryRing<int>(capacity: 32);

            _manager.TrySpawn(new SpawnRequest(), out var descriptor, out _);
            _entityRef = descriptor.Ref;
            _descriptor = (SnapshotProbeDescriptor)descriptor;
            ((IEntityWithComponents)descriptor).TryAddComponent(new ProbeTag { Value = 0 });

            _driver = new ResimulationDriver<int>(
                _store,
                _history,
                ApplyDelta,
                _ => _stepCount++);
        }

        private void ApplyDelta(uint tick, int delta)
        {
            _applied.Add((tick, delta));

            if (_manager.TryGetEntity(_entityRef, out var d)
                && d is IEntityWithComponents c
                && c.TryGetComponent<ProbeTag>(out var tag))
            {
                c.TryReplaceComponent(new ProbeTag { Value = tag.Value + delta });
            }
        }

        private int ReadTag()
        {
            if (_manager.TryGetEntity(_entityRef, out var d)
                && d is IReadOnlyEntityWithComponents c
                && c.TryGetComponent<ProbeTag>(out var tag))
                return tag.Value;
            return -1;
        }

        // ── RecordTick honesty and ordering ──

        [Test]
        public void RT1_RecordTick_RecordsInputsAndCapturesSnapshot()
        {
            SetupSim();

            _driver.RecordTick(2, 5, 7);

            Assert.AreEqual(2, _history.Get(2).Count, "RecordTick must record its inputs");
            Assert.AreEqual(5, _history.Get(2)[0]);
            Assert.AreEqual(7, _history.Get(2)[1]);
            Assert.IsTrue(_store.TryGet(2, out _), "RecordTick must capture the snapshot");

            // Zero inputs is an explicit capture-only bookkeeping call.
            _driver.RecordTick(3);
            Assert.IsTrue(_store.TryGet(3, out _));
            Assert.AreEqual(0, _history.Get(3).Count);
        }

        [Test]
        public void RT2_RecordTick_CapturesStateAtCallTime()
        {
            SetupSim();

            _descriptor.TryReplaceComponent(new ProbeTag { Value = 42 });
            _driver.RecordTick(1, 0);

            Assert.IsTrue(_store.TryGet(1, out var snapshot));
            Assert.AreEqual(1, snapshot.Entities.Length);
            Assert.AreEqual(42, ((ProbeTag)snapshot.Entities[0].Components[0].Value).Value,
                "The captured snapshot must reflect the state at the call");
        }

        // ── Replay contract: exact half-open interval ──

        [Test]
        public void RC1_Replay_UsesExactHalfOpenInterval()
        {
            SetupSim();

            // Per-tick protocol: apply input t+1 for tick t, then record it.
            for (uint t = 0; t < 5; t++)
            {
                ApplyDelta(t, (int)t + 1);
                _driver.RecordTick(t, (int)t + 1);
            }

            _applied.Clear();
            _stepCount = 0;

            // Snapshot 1 is end-of-tick 1 (input 1 applied). Replay (1, 3]:
            // inputs for ticks 2 and 3 only; input 1 is already in snapshot 1.
            Assert.IsTrue(_driver.Resimulate(fromTick: 1, toTick: 3));

            Assert.AreEqual(2, _applied.Count);
            Assert.AreEqual((2u, 3), _applied[0]);
            Assert.AreEqual((3u, 4), _applied[1]);
            Assert.AreEqual(2, _stepCount, "One fixed-graph step per replayed tick");
        }

        [Test]
        public void RC2_EmptyInterval_IsRestoreOnly()
        {
            SetupSim();

            for (uint t = 0; t < 3; t++)
            {
                ApplyDelta(t, (int)t + 1);
                _driver.RecordTick(t, (int)t + 1);
            }

            _applied.Clear();
            _stepCount = 0;

            // S == N: restore only, no inputs, no graph steps.
            Assert.IsTrue(_driver.Resimulate(fromTick: 2, toTick: 2));

            Assert.AreEqual(0, _applied.Count);
            Assert.AreEqual(0, _stepCount);
            Assert.AreEqual(6, ReadTag(), "State must be the end-of-tick-2 snapshot state (1+2+3)");
        }

        [Test]
        public void RC3_TargetBeforeSource_Throws()
        {
            SetupSim();

            Assert.Throws<ArgumentException>(
                () => _driver.Resimulate(fromTick: 3, toTick: 2));
        }

        [Test]
        public void RC4_ControlVsReplay_EndStateEquality()
        {
            SetupSim();

            // Control run: ticks 0..5, inputs 1..6, end state 21.
            for (uint t = 0; t < 6; t++)
            {
                ApplyDelta(t, (int)t + 1);
                _driver.RecordTick(t, (int)t + 1);
            }

            Assert.IsTrue(_store.TryGet(5, out var controlSnapshot));
            Assert.AreEqual(21, ReadTag());

            _applied.Clear();
            _stepCount = 0;

            // Roll back to end-of-tick 2 (state 3) and replay (2, 5].
            Assert.IsTrue(_driver.Resimulate(fromTick: 2, toTick: 5));
            _store.Capture(5);
            Assert.IsTrue(_store.TryGet(5, out var replaySnapshot));

            Assert.AreEqual(21, ReadTag());
            Assert.IsTrue(controlSnapshot.StateEquals(replaySnapshot),
                "Control and replayed runs must end with equal complete declared state");
        }

        // ── History honesty: eviction and late input ──

        [Test]
        public void HS1_EvictedInputHistory_FailsHonestly()
        {
            SetupSim();

            var tinyHistory = new TickHistoryRing<int>(capacity: 2);
            var driver = new ResimulationDriver<int>(_store, tinyHistory, ApplyDelta, _ => _stepCount++);

            for (uint t = 0; t < 5; t++)
            {
                tinyHistory.Record(t, (int)t + 1);
                _store.Capture(t);
            }
            // Retained input window is now {3, 4}; tick 1 was evicted.

            _applied.Clear();
            Assert.IsFalse(driver.Resimulate(fromTick: 1, toTick: 4),
                "Replay over evicted input history must fail honestly");
            Assert.AreEqual(0, _applied.Count, "A failed replay must apply nothing");

            // Tick 3 is inside the window: this replay is trustworthy.
            _applied.Clear();
            Assert.IsTrue(driver.Resimulate(fromTick: 3, toTick: 4));
            Assert.AreEqual(1, _applied.Count);
            Assert.AreEqual((4u, 5), _applied[0]);
        }

        [Test]
        public void HS2_LateRecord_RejectedAndReplayStaysCorrect()
        {
            SetupSim();

            var history = new TickHistoryRing<int>(capacity: 3);
            for (uint t = 1; t <= 4; t++)
                history.Record(t, (int)t * 10);
            // Tick 1 was evicted by the ring.

            Assert.Throws<InvalidOperationException>(
                () => history.Record(1, 99),
                "A record older than the oldest retained tick is late and must be rejected");

            // Recording onto a still-retained tick is legitimate.
            history.Record(2, 50);
            Assert.AreEqual(2, history.Get(2).Count);
            Assert.AreEqual(20, history.Get(2)[0]);
            Assert.AreEqual(50, history.Get(2)[1]);

            // The replay window is intact: replay (1, 4] over the retained
            // window {2, 3, 4} applies every retained payload in record order.
            for (uint t = 1; t <= 4; t++)
                _store.Capture(t);

            var driver = new ResimulationDriver<int>(_store, history, ApplyDelta, _ => _stepCount++);
            _applied.Clear();

            Assert.IsTrue(driver.Resimulate(fromTick: 1, toTick: 4));
            Assert.AreEqual(4, _applied.Count);
            Assert.AreEqual((2u, 20), _applied[0]);
            Assert.AreEqual((2u, 50), _applied[1]);
            Assert.AreEqual((3u, 30), _applied[2]);
            Assert.AreEqual((4u, 40), _applied[3]);
        }

        [Test]
        public void HS3_MultiplePayloadsPerTick_KeptInRecordOrder()
        {
            var history = new TickHistoryRing<string>(capacity: 8);
            history.Record(1, "a");
            history.Record(1, "b");
            history.Record(2, "c");
            history.Record(2, "d");

            Assert.AreEqual(2, history.Get(1).Count);
            Assert.AreEqual("a", history.Get(1)[0]);
            Assert.AreEqual("b", history.Get(1)[1]);
            Assert.AreEqual("c", history.Get(2)[0]);
            Assert.AreEqual("d", history.Get(2)[1]);
        }

        [Test]
        public void HS4_EmptyInputHistory_FailsHonestlyOnNonEmptyInterval()
        {
            SetupSim();

            // SetupSim's history has never recorded anything: IsEmpty is true.
            Assert.IsTrue(_history.IsEmpty);
            _store.Capture(1);

            var driver = new ResimulationDriver<int>(_store, _history, ApplyDelta, _ => _stepCount++);
            _applied.Clear();

            // Empty history over a non-empty interval: the replay would apply
            // zero inputs and silently diverge from the control run — it must
            // fail honestly instead.
            Assert.IsFalse(driver.Resimulate(fromTick: 1, toTick: 3),
                "Replay over an empty input history must fail honestly");
            Assert.AreEqual(0, _applied.Count);
            Assert.AreEqual(0, _stepCount);

            // An empty interval over empty history is a restore only and is
            // legitimate: no inputs are needed.
            Assert.IsTrue(driver.Resimulate(fromTick: 1, toTick: 1));
            Assert.AreEqual(0, _stepCount);

            // Recording one input makes the history non-empty and the interval
            // replayable again.
            _history.Record(2, 7);
            Assert.IsFalse(_history.IsEmpty);
            _applied.Clear();
            _stepCount = 0;
            Assert.IsTrue(driver.Resimulate(fromTick: 1, toTick: 3));
            Assert.AreEqual(1, _applied.Count);
            Assert.AreEqual((2u, 7), _applied[0]);
        }

        [Test]
        public void BND1_TargetAtUnsignedMax_TerminatesAndReplaysCorrectly()
        {
            SetupSim();

            // Snapshot at uint.MaxValue - 1 with state 5, input 7 recorded for
            // uint.MaxValue. A uint replay counter would wrap at uint.MaxValue
            // and loop forever; the driver iterates in the wider unsigned type.
            ApplyDelta(0, 5);
            _store.Capture(uint.MaxValue - 1);
            _history.Record(uint.MaxValue, 7);

            _applied.Clear();
            _stepCount = 0;

            Assert.IsTrue(_driver.Resimulate(uint.MaxValue - 1, uint.MaxValue));
            Assert.AreEqual(1, _applied.Count);
            Assert.AreEqual((uint.MaxValue, 7), _applied[0]);
            Assert.AreEqual(1, _stepCount);
            Assert.AreEqual(12, ReadTag());

            // S == N == uint.MaxValue is the documented restore-only empty
            // interval: it must terminate, not loop forever, and leave the
            // restored state untouched.
            _store.Capture(uint.MaxValue);
            _applied.Clear();
            _stepCount = 0;
            Assert.IsTrue(_driver.Resimulate(uint.MaxValue, uint.MaxValue));
            Assert.AreEqual(0, _applied.Count);
            Assert.AreEqual(0, _stepCount);
            Assert.AreEqual(12, ReadTag());
        }

        // ── Restore honesty: write failures and respawn failures ──

        [Test]
        public void RF1_ComponentWriteFailure_ReturnsFalseNotSuccess()
        {
            SetupSim();
            _store.Capture(1);

            _descriptor.FailWrites = true;
            Assert.IsFalse(_store.Restore(1),
                "Restore must report failure when a component write fails");
        }

        [Test]
        public void RF2_PartialWriteFailure_ReturnsFalse()
        {
            SetupSim();

            _manager.TrySpawn(new SpawnRequest(), out var second, out _);
            var secondDescriptor = (SnapshotProbeDescriptor)second;
            ((IEntityWithComponents)second).TryAddComponent(new ProbeTag { Value = 5 });

            _store.Capture(1);

            secondDescriptor.FailWrites = true;
            Assert.IsFalse(_store.Restore(1),
                "A partial component-write failure must not be presented as success");
        }

        [Test]
        public void RF3_RespawnFailure_Throws()
        {
            SetupSim();
            _store.Capture(1);

            ((SnapshotProbeNative)_descriptor.EntityObject).Alive = false;
            _manager.FailNextNativeCreation = true;

            Assert.Throws<InvalidOperationException>(
                () => _store.Restore(1),
                "A failed respawn is fatal to rollback correctness and must surface");
        }

        [Test]
        public void RF4_RepeatedSameTickRestore_IsIdempotentRebuild()
        {
            SetupSim();
            _store.Capture(1);

            Assert.IsTrue(_store.Restore(1));
            Assert.IsTrue(_store.Restore(1), "Restoring the active tick is a documented rebuild");

            _descriptor.TryReplaceComponent(new ProbeTag { Value = 99 });
            Assert.IsTrue(_store.Restore(1));
            Assert.AreEqual(0, ReadTag(), "Every rebuild converges to the snapshot state");
            Assert.IsTrue(_store.Restore(1));
            Assert.AreEqual(0, ReadTag());
        }

        // ── Capture exclusion contract ──

        [Test]
        public void EX1_NonDebuggableEntity_RecordedAsExclusionAndPreserved()
        {
            _manager = NewManager();
            _store = new SnapshotRingBuffer(_manager, capacity: 8);

            _manager.TrySpawn(new SpawnRequest(), out var first, out _);
            _manager.NextSpawnNonDebuggable = true;
            _manager.TrySpawn(new SpawnRequest(), out var second, out _);

            Assert.IsFalse(second is IDebuggableEntityDescriptor,
                "Test precondition: the second entity exposes no enumeration facet");

            ((IEntityWithComponents)first).TryAddComponent(new ProbeTag { Value = 1 });
            _store.Capture(1);

            Assert.IsTrue(_store.TryGet(1, out var snapshot));
            Assert.AreEqual(1, snapshot.Entities.Length);
            Assert.AreEqual(1, snapshot.ExcludedEntityRefs.Length);
            Assert.AreEqual(second.Ref, snapshot.ExcludedEntityRefs[0]);

            // Mutate both entities after capture.
            ((IEntityWithComponents)second).TryAddComponent(new ProbeTag { Value = 77 });
            ((IEntityWithComponents)first).TryReplaceComponent(new ProbeTag { Value = 50 });

            Assert.IsTrue(_store.Restore(1));

            // The captured entity is reconciled to the snapshot.
            Assert.IsTrue(_manager.TryGetEntity(first.Ref, out var restoredFirst));
            Assert.IsTrue(((IReadOnlyEntityWithComponents)restoredFirst).TryGetComponent<ProbeTag>(out var tagA));
            Assert.AreEqual(1, tagA.Value);

            // The excluded entity is preserved untouched: the snapshot never
            // observed it, so restore must not destroy state it never captured.
            Assert.IsTrue(_manager.HasEntity(second.Ref));
            Assert.IsTrue(_manager.TryGetEntity(second.Ref, out var restoredSecond));
            Assert.IsTrue(((IReadOnlyEntityWithComponents)restoredSecond).TryGetComponent<ProbeTag>(out var tagB));
            Assert.AreEqual(77, tagB.Value,
                "Declared exclusions are preserved with their post-capture state");
        }

        [Test]
        public void EX2_PostCaptureSpawn_DespawnedOnRestore()
        {
            _manager = NewManager();
            _store = new SnapshotRingBuffer(_manager, capacity: 8);

            _manager.TrySpawn(new SpawnRequest(), out var first, out _);
            _store.Capture(1);

            _manager.TrySpawn(new SpawnRequest(), out var later, out _);
            Assert.IsTrue(_manager.HasEntity(later.Ref));

            Assert.IsTrue(_store.Restore(1));
            Assert.IsFalse(_manager.HasEntity(later.Ref),
                "Entities spawned after capture are outside the snapshot and are rolled back");
            Assert.IsTrue(_manager.HasEntity(first.Ref));
        }

        [Test]
        public void EX3_EmptyManager_CapturesAndRestoresHonestly()
        {
            _manager = NewManager();
            _store = new SnapshotRingBuffer(_manager, capacity: 8);

            _store.Capture(1);

            Assert.IsTrue(_store.TryGet(1, out var snapshot));
            Assert.AreEqual(0, snapshot.Entities.Length);
            Assert.AreEqual(0, snapshot.ExcludedEntityRefs.Length);

            Assert.IsTrue(_store.Restore(1));
            Assert.AreEqual(0, CountLive(_manager));
        }

        private static int CountLive(IEntityManager manager)
        {
            int count = 0;
            foreach (var entityRef in manager.AllRefs)
                if (manager.HasEntity(entityRef))
                    count++;
            return count;
        }

        private static T FindComponent<T>(EntitySnapshot entity)
        {
            foreach (var component in entity.Components)
                if (component.Type == typeof(T))
                    return (T)component.Value;
            throw new InvalidOperationException($"Component {typeof(T).Name} not captured.");
        }

        // ── Natively dead registrations: reconcile and respawn ──

        [Test]
        public void GH1_NativelyDeadEntity_RespawnedUnderOriginalRef()
        {
            SetupSim();
            _descriptor.TryReplaceComponent(new ProbeTag { Value = 7 });
            _store.Capture(1);

            // Destroy the native entity directly, bypassing the manager.
            ((SnapshotProbeNative)_descriptor.EntityObject).Alive = false;

            Assert.IsTrue(_store.Restore(1));

            Assert.IsTrue(_manager.HasEntity(_entityRef));
            _manager.TryGetEntity(_entityRef, out var restored);
            Assert.IsTrue(restored.IsAlive);
            Assert.AreNotSame(_descriptor, restored, "Restore produces a fresh descriptor under the original ref");
            Assert.AreEqual(7, ReadTag());
        }

        [Test]
        public void GH2_NativelyDeadEntityAbsentFromSnapshot_Reconciled()
        {
            SetupSim();
            _store.Capture(1);

            // Spawned after the capture: absent from the snapshot.
            _manager.TrySpawn(new SpawnRequest(), out var second, out _);
            ((SnapshotProbeNative)((SnapshotProbeDescriptor)second).EntityObject).Alive = false;

            Assert.IsTrue(_store.Restore(1));

            Assert.IsFalse(_manager.HasEntity(second.Ref),
                "A natively dead registration absent from the snapshot is reconciled away");
            Assert.IsTrue(_manager.HasEntity(_entityRef));
        }

        // ── Reference-type copy policy ──

        [Test]
        public void RP1_UnregisteredReferenceType_CaptureThrowsAndStoreUnchanged()
        {
            SetupSim();
            ((IEntityWithComponents)_descriptor).TryAddComponent(new ProbeBag { Value = 1 });

            Assert.Throws<InvalidOperationException>(() => _store.Capture(1));
            Assert.IsFalse(_store.TryGet(1, out _),
                "A rejected capture must not land in the ring");
        }

        [Test]
        public void RP2_Translator_IsolatesSnapshotAndLiveState()
        {
            SetupSim();

            _store.RegisterCopyTranslator(typeof(ProbeBag),
                value => new ProbeBag { Value = ((ProbeBag)value).Value });

            var live = new ProbeBag { Value = 1 };
            ((IEntityWithComponents)_descriptor).TryAddComponent(live);
            _store.Capture(1);

            // Mutate the live instance through its reference.
            live.Value = 99;

            Assert.IsTrue(_store.TryGet(1, out var snapshot));
            var captured = FindComponent<ProbeBag>(snapshot.Entities[0]);
            Assert.AreEqual(1, captured.Value, "The captured value must be an isolated copy");
            Assert.AreNotSame(live, captured);

            Assert.IsTrue(_store.Restore(1));
            _manager.TryGetEntity(_entityRef, out var restored);
            Assert.IsTrue(((IReadOnlyEntityWithComponents)restored).TryGetComponent<ProbeBag>(out var restoredBag));
            Assert.AreEqual(1, restoredBag.Value);
            Assert.AreNotSame(captured, restoredBag,
                "Restore must isolate the restored value from the snapshot");

            // Mutating the restored live state must not touch the snapshot.
            restoredBag.Value = 50;
            Assert.AreEqual(1, captured.Value);
        }

        [Test]
        public void RP3_SharedComponent_DeclaredShareIsByDesign()
        {
            SetupSim();

            _store.AllowSharedComponent(typeof(ProbeBag));

            var live = new ProbeBag { Value = 4 };
            ((IEntityWithComponents)_descriptor).TryAddComponent(live);
            _store.Capture(1);

            Assert.IsTrue(_store.TryGet(1, out var snapshot));
            Assert.AreSame(live, FindComponent<ProbeBag>(snapshot.Entities[0]),
                "A shareable declaration shares the reference by design");

            Assert.IsTrue(_store.Restore(1));
            _manager.TryGetEntity(_entityRef, out var restored);
            Assert.IsTrue(((IReadOnlyEntityWithComponents)restored).TryGetComponent<ProbeBag>(out var restoredBag));
            Assert.AreSame(live, restoredBag);
        }

        [Test]
        public void RP4_ValueTypeComponent_NeedsNoPolicy_RoundTrips()
        {
            SetupSim();
            ((IEntityWithComponents)_descriptor).TryAddComponent(new ProbePos { X = 1, Y = 2 });
            _store.Capture(1);

            ((IEntityWithComponents)_descriptor).TryReplaceComponent(new ProbePos { X = 9, Y = 9 });
            Assert.IsTrue(_store.Restore(1));

            _manager.TryGetEntity(_entityRef, out var restored);
            Assert.IsTrue(((IReadOnlyEntityWithComponents)restored).TryGetComponent<ProbePos>(out var pos));
            Assert.AreEqual(1, pos.X);
            Assert.AreEqual(2, pos.Y);
        }

        // ── Metadata coverage ──

        [Test]
        public void MD1_Ownership_CapturedAndRestored()
        {
            _manager = NewManager();
            _store = new SnapshotRingBuffer(_manager, capacity: 8);

            _manager.TrySpawn(
                new SpawnRequest().WithOwnership(EEntityOwnership.LOCAL),
                out var descriptor,
                out _);
            _store.Capture(1);

            ((AEntityDescriptor)descriptor).Ownership = EEntityOwnership.HOST;
            Assert.IsTrue(_store.Restore(1));
            Assert.AreEqual(EEntityOwnership.LOCAL, ((AEntityDescriptor)descriptor).Ownership,
                "Ownership is part of the declared snapshot state");
        }

        [Test]
        public void MD2_StasisEntity_NotCapturedNorResurrected()
        {
            _manager = NewManager();
            _store = new SnapshotRingBuffer(_manager, capacity: 8);

            _manager.TrySpawn(new SpawnRequest(), out var first, out _);
            _manager.TrySpawn(new SpawnRequest(), out var second, out _);

            Assert.IsTrue(_manager.TryDespawnToStasis(second.Ref));
            ((IEntityWithComponents)first).TryAddComponent(new ProbeTag { Value = 3 });

            _store.Capture(1);
            Assert.IsTrue(_store.TryGet(1, out var snapshot));
            Assert.AreEqual(1, snapshot.Entities.Length,
                "A stasis entity leaves the registration surface: it is not captured");

            Assert.IsTrue(_store.Restore(1));
            Assert.IsFalse(_manager.HasEntity(second.Ref),
                "Restore must not resurrect stasis entities");

            // The stasis respawn path is untouched by restore.
            Assert.IsTrue(_manager.TryRespawn(second.Ref, out _, out _));
            Assert.IsTrue(_manager.HasEntity(second.Ref));
        }

        [Test]
        public void MD3_PrototypeLink_OutsideTheSnapshotContract()
        {
            var manager = new ArchECSEntityManager(worldId: 0);
            manager.Prototypes.TryAddPrototype(
                new PrototypeRef("probe-arch"),
                new List<object> { new ProbePos { X = 3, Y = 4 } });

            manager.TrySpawn(new SpawnRequest().WithPrototype("probe-arch"), out var descriptor, out _);
            Assert.IsTrue(((IEntityWithPrototype)descriptor).HasPrototype);

            var store = new SnapshotRingBuffer(manager, capacity: 8);
            store.Capture(1);

            manager.TryDespawn(descriptor.Ref);
            Assert.IsTrue(store.Restore(1));

            manager.TryGetEntity(descriptor.Ref, out var restored);
            Assert.IsTrue(((IReadOnlyEntityWithComponents)restored).TryGetComponent<ProbePos>(out var pos),
                "Prototype-provided components are captured and restored");
            Assert.AreEqual(3, pos.X);

            Assert.IsFalse(((IEntityWithPrototype)restored).HasPrototype,
                "Declared contract: the prototype link is not restorable through the public " +
                "descriptor contracts; the respawn carries the captured component state only");
        }

        // ── Eviction boundary across store and history ──

        [Test]
        public void EV1_ReplayAcrossEvictionBoundary_FailsOnSnapshotEvenWithGoodHistory()
        {
            SetupSim();

            var tinyStore = new SnapshotRingBuffer(_manager, capacity: 3);
            var driver = new ResimulationDriver<int>(tinyStore, _history, ApplyDelta, _ => _stepCount++);

            for (uint t = 1; t <= 5; t++)
            {
                _history.Record(t, (int)t);
                tinyStore.Capture(t);
            }
            // Store retains {3, 4, 5}; history retains all of 1..5.

            _applied.Clear();
            Assert.IsFalse(driver.Resimulate(fromTick: 1, toTick: 5),
                "Snapshot eviction fails the replay even when input history is intact");
            Assert.AreEqual(0, _applied.Count);

            _applied.Clear();
            Assert.IsTrue(driver.Resimulate(fromTick: 3, toTick: 5));
            Assert.AreEqual(2, _applied.Count);
        }

        // ── Restore into a manager with live entities ──

        [Test]
        public void LV1_RestoreConvergesExactlyToSnapshot()
        {
            SetupSim();

            _descriptor.TryReplaceComponent(new ProbeTag { Value = 2 });
            _store.Capture(1);
            Assert.IsTrue(_store.TryGet(1, out var snapshot));

            // Post-capture churn: a new entity, an ownership change, a
            // component add, and a value mutation.
            _manager.TrySpawn(new SpawnRequest(), out var later, out _);
            _descriptor.Ownership = EEntityOwnership.CLIENT;
            ((IEntityWithComponents)_descriptor).TryAddComponent(new ProbePos { X = 8, Y = 8 });
            _descriptor.TryReplaceComponent(new ProbeTag { Value = 60 });

            Assert.IsTrue(_store.Restore(1));

            Assert.IsFalse(_manager.HasEntity(later.Ref));
            Assert.AreEqual(EEntityOwnership.NONE, _descriptor.Ownership);
            Assert.IsFalse(((IEntityWithComponents)_descriptor).HasComponent<ProbePos>());
            Assert.AreEqual(2, ReadTag());

            // A fresh capture of the reconciled world equals the snapshot.
            _store.Capture(2);
            Assert.IsTrue(_store.TryGet(2, out var recaptured));
            Assert.IsTrue(snapshot.StateEquals(recaptured),
                "Restore converges the manager to exactly the snapshot state");
        }
    }
}
