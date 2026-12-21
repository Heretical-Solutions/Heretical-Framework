using System.Collections.Generic;

namespace HereticalSolutions.Entities.Snapshots
{
    /// <summary>
    /// Per-tick snapshot of an entire world managed by an <see cref="IEntityManager"/>.
    /// Entities are stored in ascending <see cref="EntityRef.Id"/> order so capture and
    /// comparison are deterministic (stable iteration ordering).
    ///
    /// Declared coverage: every live entity whose descriptor exposes
    /// <see cref="IDebuggableEntityDescriptor"/> is captured with its components
    /// (under the store's copy policy) and its ownership. Registered entities
    /// whose descriptor does not expose that facet are recorded in
    /// <see cref="ExcludedEntityRefs"/> instead of captured: they cannot be
    /// enumerated, restore preserves them untouched rather than destroying
    /// state it never observed, and they are never recreated. Natively dead
    /// registrations are neither captured nor excluded — restore reconciles and
    /// respawns them under their original refs.
    /// </summary>
    public sealed class WorldSnapshot
    {
        public uint Tick;
        public int WorldId;

        /// <summary>Entities alive at this tick, sorted by ref id.</summary>
        public EntitySnapshot[] Entities;

        /// <summary>
        /// Live, registered entities the snapshot deliberately did not capture
        /// because their descriptor exposes no component-enumeration facet,
        /// sorted by ref id. Empty (never null after a store capture) when no
        /// such entity existed at capture time.
        /// </summary>
        public EntityRef[] ExcludedEntityRefs;

        /// <summary>
        /// Look up an entity snapshot by ref. The array is sorted by id, so this is a
        /// binary search on id with a generation equality check.
        /// </summary>
        public bool TryGetEntity(EntityRef entityRef, out EntitySnapshot snapshot)
        {
            int lo = 0, hi = Entities.Length - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                long midId = Entities[mid].Ref.Id;
                if (midId < entityRef.Id) lo = mid + 1;
                else if (midId > entityRef.Id) hi = mid - 1;
                else
                {
                    if (Entities[mid].Ref.Generation == entityRef.Generation)
                    {
                        snapshot = Entities[mid];
                        return true;
                    }
                    snapshot = default;
                    return false;
                }
            }
            snapshot = default;
            return false;
        }

        /// <summary>
        /// True when the ref is recorded as a deliberate capture exclusion.
        /// </summary>
        public bool IsExcluded(EntityRef entityRef)
        {
            if (ExcludedEntityRefs == null)
                return false;

            for (int i = 0; i < ExcludedEntityRefs.Length; i++)
                if (ExcludedEntityRefs[i] == entityRef)
                    return true;

            return false;
        }

        /// <summary>
        /// Structural equality against another snapshot (same tick ordering, same refs,
        /// same ownership, same component values, same exclusions). Used by
        /// rollback/resim determinism checks to compare complete declared state.
        /// </summary>
        public bool StateEquals(WorldSnapshot other, IEqualityComparer<object> componentComparer = null)
        {
            if (other == null) return false;
            if (WorldId != other.WorldId) return false;
            if (Entities.Length != other.Entities.Length) return false;

            var comparer = componentComparer ?? EqualityComparer<object>.Default;

            for (int i = 0; i < Entities.Length; i++)
            {
                ref var a = ref Entities[i];
                ref var b = ref other.Entities[i];

                if (a.Ref != b.Ref) return false;
                if (a.Ownership != b.Ownership) return false;
                if (a.Components.Length != b.Components.Length) return false;

                for (int j = 0; j < a.Components.Length; j++)
                {
                    if (a.Components[j].Type != b.Components[j].Type) return false;
                    if (!comparer.Equals(a.Components[j].Value, b.Components[j].Value)) return false;
                }
            }

            int excludedA = ExcludedEntityRefs?.Length ?? 0;
            int excludedB = other.ExcludedEntityRefs?.Length ?? 0;
            if (excludedA != excludedB) return false;

            for (int i = 0; i < excludedA; i++)
                if (ExcludedEntityRefs[i] != other.ExcludedEntityRefs[i])
                    return false;

            return true;
        }
    }
}
