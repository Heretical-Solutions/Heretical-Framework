using System;
using System.Collections.Generic;

namespace HereticalSolutions.Entities.Snapshots
{
    /// <summary>
    /// Snapshot capture/restore engine over one <see cref="IEntityManager"/>.
    ///
    /// Capture: reads every live entity via <see cref="IDebuggableEntityDescriptor"/>
    /// (the tooling facet), records each entity's ownership, and captures every
    /// component value under the store's declared copy policy. Registered
    /// entities whose descriptor exposes no enumeration facet are recorded as
    /// declared exclusions instead of silently dropped; natively dead
    /// registrations are skipped because restore reconciles and respawns them.
    ///
    /// Restore: a full reconcile against the snapshot — despawn live entities
    /// the snapshot neither captured nor excluded, respawn captured entities
    /// that are missing or natively dead under their original pre-allocated ref
    /// (so cross-references survive rollback), remove components added after
    /// capture, overwrite component values and ownership, and report failure
    /// honestly when any step cannot complete. Restoring a tick that is already
    /// active is a documented rebuild and is idempotent.
    ///
    /// Copy policy for component values: value types and strings copy directly
    /// (a boxed struct is an independent copy; strings are immutable). Other
    /// reference types require either a registered copy translator
    /// (<see cref="RegisterCopyTranslator"/>, applied at capture and again at
    /// restore so neither side aliases the other) or an explicit
    /// immutable/shareable declaration (<see cref="AllowSharedComponent"/>);
    /// an unregistered reference type throws from capture before the snapshot
    /// is stored. Deep-copy granularity is the component value: a struct
    /// component whose fields are reference types shares those fields unless a
    /// translator isolates them — embedded entity references stay valid across
    /// restore because restore preserves logical refs.
    ///
    /// This is the correctness-baseline implementation over the public entity-manager
    /// contracts; a raw archetype-chunk memcpy path is a possible later optimization.
    /// </summary>
    public sealed class SnapshotRingBuffer : ISnapshotStore
    {
        private readonly IEntityManager _manager;
        private readonly int _capacity;
        private readonly Dictionary<uint, WorldSnapshot> _byTick = new Dictionary<uint, WorldSnapshot>();
        private readonly Queue<uint> _evictionOrder = new Queue<uint>();

        // Copy-policy seams (declared-policy direction, kept local to this
        // store): translators isolate reference-type values; shareable
        // declarations opt a type out of isolation by design.
        private readonly Dictionary<Type, Func<object, object>> _copyTranslators = new Dictionary<Type, Func<object, object>>();
        private readonly HashSet<Type> _shareableComponents = new HashSet<Type>();

        // Scratch reused across captures to avoid per-tick allocations.
        private readonly List<EntitySnapshot> _entityScratch = new List<EntitySnapshot>(256);
        private readonly List<EntityRef> _excludedScratch = new List<EntityRef>(32);

        public SnapshotRingBuffer(IEntityManager manager, int capacity = 64)
        {
            _manager = manager ?? throw new ArgumentNullException(nameof(manager));
            _capacity = Math.Max(1, capacity);
        }

        public int Capacity => _capacity;

        public uint OldestTick => _evictionOrder.Count > 0 ? _evictionOrder.Peek() : 0;
        public uint NewestTick { get; private set; }

        /// <summary>
        /// Register a deep-copy translator for a reference-type component
        /// type. The translator receives the live (or captured) boxed value and
        /// must return an isolated copy; it is applied at capture and again at
        /// restore, so live state and stored snapshots never alias each other
        /// through that type. Returning null is an error.
        /// </summary>
        public void RegisterCopyTranslator(Type componentType, Func<object, object> copy)
        {
            if (componentType == null)
                throw new ArgumentNullException(nameof(componentType));
            if (copy == null)
                throw new ArgumentNullException(nameof(copy));

            _copyTranslators[componentType] = copy;
        }

        /// <summary>
        /// Declare a component type immutable/shareable: its reference is
        /// captured and restored by reference, shared between the snapshot and
        /// live state by design. The declaration is the consumer's promise not
        /// to mutate the value in place.
        /// </summary>
        public void AllowSharedComponent(Type componentType)
        {
            if (componentType == null)
                throw new ArgumentNullException(nameof(componentType));

            _shareableComponents.Add(componentType);
        }

        /// <summary>
        /// Store an externally captured world snapshot under the same
        /// retention, eviction, and capacity rules as <see cref="Capture"/>:
        /// storing a tick that is already retained replaces the earlier record
        /// (the capture's re-capture behavior), and storing beyond the capacity
        /// evicts the oldest retained tick. Returns false when the snapshot
        /// cannot be stored — a null entity array, a snapshot whose tick
        /// disagrees with the supplied tick, or an entity with a null component
        /// array — and throws when the snapshot itself is null (programmer
        /// error). The stored snapshot is held by reference, so the caller must
        /// not mutate it afterwards. A stored snapshot restores through
        /// <see cref="Restore"/> with the same reconcile semantics and the same
        /// copy policy as a captured one.
        /// </summary>
        public bool TryStore(uint tick, WorldSnapshot snapshot)
        {
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));

            if (snapshot.Entities == null || snapshot.Tick != tick)
                return false;

            for (int i = 0; i < snapshot.Entities.Length; i++)
                if (snapshot.Entities[i].Components == null)
                    return false;

            Store(tick, snapshot);
            return true;
        }

        public void Capture(uint tick)
        {
            _entityScratch.Clear();
            _excludedScratch.Clear();

            foreach (var entityRef in _manager.AllRefs)
            {
                if (!_manager.TryGetEntity(entityRef, out var descriptor))
                    continue; // not resolvable under the manager's reference contract

                if (!descriptor.IsAlive)
                    continue; // natively dead registration: restore reconciles and respawns it

                if (!(descriptor is IDebuggableEntityDescriptor debuggable))
                {
                    // Declared exclusion: the facet is required to enumerate
                    // components, so the entity cannot be captured. Restore
                    // preserves it untouched rather than destroying state the
                    // snapshot never observed.
                    _excludedScratch.Add(entityRef);
                    continue;
                }

                var componentTypes = new List<Type>(debuggable.AllComponentTypes);
                var components = new CapturedComponent[componentTypes.Count];

                for (int i = 0; i < componentTypes.Count; i++)
                {
                    var type = componentTypes[i];
                    object value = null;
                    if (descriptor is IReadOnlyEntityWithComponents read)
                        read.TryGetComponent(type, out value);

                    // Copy policy applies before the value enters the snapshot.
                    components[i] = new CapturedComponent
                    {
                        Type = type,
                        Value = ApplyValuePolicy(type, value),
                    };
                }

                var ownership = descriptor is IReadOnlyEntityWithOwnership owned
                    ? owned.Ownership
                    : EEntityOwnership.NONE;

                _entityScratch.Add(new EntitySnapshot
                {
                    Ref = entityRef,
                    Ownership = ownership,
                    Components = components,
                });
            }

            // Deterministic ordering by ref id.
            _entityScratch.Sort((a, b) => a.Ref.Id.CompareTo(b.Ref.Id));
            _excludedScratch.Sort((a, b) => a.Id.CompareTo(b.Id));

            var snapshot = new WorldSnapshot
            {
                Tick = tick,
                WorldId = _manager.WorldId,
                Entities = _entityScratch.ToArray(),
                ExcludedEntityRefs = _excludedScratch.ToArray(),
            };

            Store(tick, snapshot);
        }

        public bool TryGet(uint tick, out WorldSnapshot snapshot)
            => _byTick.TryGetValue(tick, out snapshot);

        public bool Restore(uint tick)
        {
            if (!_byTick.TryGetValue(tick, out var snapshot))
                return false;

            // Failure accounting: the reconcile is not transactional, so any
            // failed step makes the result honestly false. The world may be
            // partially reconciled — the caller must not trust it until a
            // later restore or re-sync succeeds.
            bool allOk = true;

            // 1. Despawn live entities the snapshot neither captured nor
            //    excluded (spawned after capture, or outside the contract).
            _liveScratch.Clear();
            foreach (var entityRef in _manager.AllRefs)
                _liveScratch.Add(entityRef);

            foreach (var entityRef in _liveScratch)
            {
                if (snapshot.TryGetEntity(entityRef, out _))
                    continue; // captured: reconciled in steps 2-3

                if (snapshot.IsExcluded(entityRef))
                    continue; // declared exclusion: preserved untouched

                if (!_manager.TryDespawn(entityRef))
                    allOk = false;
            }

            // 2. Respawn captured entities that are missing or natively dead,
            //    under their original ref (pre-allocated id + generation). Any
            //    registration occupying the slot is reconciled first so the
            //    pre-allocated claim can proceed under both registration-only
            //    and liveness-qualified manager semantics.
            foreach (var entitySnap in snapshot.Entities)
            {
                if (_manager.TryGetEntity(entitySnap.Ref, out var live) && live.IsAlive)
                    continue; // survivor: components reconciled in step 3

                // Best-effort reconcile: a natively dead or stale registration
                // is removed (slot recycled); a false result means nothing was
                // there to reconcile, which the respawn then verifies.
                _manager.TryDespawn(entitySnap.Ref);

                var request = new SpawnRequest()
                    .WithPreAllocatedRef(entitySnap.Ref)
                    .WithWorldId(snapshot.WorldId);

                if (!_manager.TrySpawn(request, out _, out var error))
                {
                    // A failed respawn is fatal to rollback correctness — surface it.
                    throw new InvalidOperationException(
                        $"Snapshot restore failed to respawn entity {entitySnap.Ref}: {error}");
                }
            }

            // 3. Overwrite components and ownership on every captured entity
            //    to match the snapshot exactly; every write must succeed.
            foreach (var entitySnap in snapshot.Entities)
            {
                if (!_manager.TryGetEntity(entitySnap.Ref, out var descriptor))
                {
                    allOk = false;
                    continue;
                }

                if (!(descriptor is IEntityWithComponents components))
                {
                    allOk = false;
                    continue;
                }

                // Remove components the entity has now but didn't have at the
                // tick. Enumeration requires the debuggable facet; without it
                // extra components cannot be detected, so the reconcile is
                // incomplete and reported as a failure.
                if (descriptor is IDebuggableEntityDescriptor debuggable)
                {
                    _removeScratch.Clear();
                    foreach (var type in debuggable.AllComponentTypes)
                    {
                        if (!HasComponent(entitySnap, type))
                            _removeScratch.Add(type);
                    }
                    foreach (var type in _removeScratch)
                    {
                        if (!components.TryRemoveComponent(type))
                            allOk = false;
                    }
                }
                else if (entitySnap.Components.Length > 0)
                {
                    allOk = false;
                }

                // Write the snapshot's components under the same copy policy
                // used at capture, so translator-backed types are isolated on
                // both sides and shared types stay shared by declaration.
                foreach (var captured in entitySnap.Components)
                {
                    var value = ApplyValuePolicy(captured.Type, captured.Value);

                    if (components.HasComponent(captured.Type))
                    {
                        if (!components.TryReplaceComponent(captured.Type, value))
                            allOk = false;
                    }
                    else
                    {
                        if (!components.TryAddComponent(captured.Type, value))
                            allOk = false;
                    }
                }

                if (descriptor is IEntityWithOwnership ownership)
                    ownership.Ownership = entitySnap.Ownership;
            }

            return allOk;
        }

        public void Prune(uint oldestKeepTick)
        {
            _pruneScratch.Clear();
            foreach (var tick in _evictionOrder)
            {
                if (tick < oldestKeepTick)
                    _pruneScratch.Add(tick);
            }
            foreach (var tick in _pruneScratch)
            {
                _byTick.Remove(tick);
            }

            // Rebuild the eviction queue without the pruned ticks.
            if (_pruneScratch.Count > 0)
            {
                var remaining = _evictionOrder.ToArray();
                _evictionOrder.Clear();
                foreach (var tick in remaining)
                    if (tick >= oldestKeepTick)
                        _evictionOrder.Enqueue(tick);
            }
        }

        public void Clear()
        {
            _byTick.Clear();
            _evictionOrder.Clear();
            NewestTick = 0;
        }

        private void Store(uint tick, WorldSnapshot snapshot)
        {
            if (_byTick.ContainsKey(tick))
            {
                _byTick[tick] = snapshot; // re-capture of the same tick overwrites
            }
            else
            {
                _byTick[tick] = snapshot;
                _evictionOrder.Enqueue(tick);

                while (_evictionOrder.Count > _capacity)
                {
                    var evicted = _evictionOrder.Dequeue();
                    _byTick.Remove(evicted);
                }
            }

            if (tick > NewestTick)
                NewestTick = tick;
        }

        private object ApplyValuePolicy(Type componentType, object value)
        {
            if (value == null)
                return null;

            if (_copyTranslators.TryGetValue(componentType, out var copy))
            {
                var copied = copy(value);
                if (copied == null)
                    throw new InvalidOperationException(
                        $"The copy translator registered for component type " +
                        $"'{componentType.Name}' returned null; it must return " +
                        $"the isolated component value.");
                return copied;
            }

            if (_shareableComponents.Contains(componentType))
                return value;

            if (componentType.IsValueType || componentType == typeof(string))
                return value;

            throw new InvalidOperationException(
                $"Component type '{componentType.Name}' is a reference type without " +
                $"a declared copy policy. Register a copy translator with " +
                $"RegisterCopyTranslator, or declare the type immutable/shareable " +
                $"with AllowSharedComponent, before capturing it.");
        }

        private static bool HasComponent(in EntitySnapshot entity, Type type)
        {
            foreach (var c in entity.Components)
                if (c.Type == type)
                    return true;
            return false;
        }

        private readonly List<EntityRef> _liveScratch = new List<EntityRef>(256);
        private readonly List<Type> _removeScratch = new List<Type>(32);
        private readonly List<uint> _pruneScratch = new List<uint>();
    }
}
