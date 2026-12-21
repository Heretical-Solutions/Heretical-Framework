using System;

namespace HereticalSolutions.Entities.Snapshots
{
    /// <summary>
    /// A captured component value taken at a snapshot tick. Struct components
    /// are boxed, so the boxed value is an independent copy; reference-type
    /// components follow the store's declared copy policy (a registered copy
    /// translator produces an isolated copy, an explicit shareable declaration
    /// shares the reference by design, and an unregistered reference type is
    /// rejected at capture).
    /// </summary>
    public struct CapturedComponent
    {
        public Type Type;
        public object Value;
    }

    /// <summary>
    /// Snapshot of one entity: its ref (id + generation, the stable identity
    /// across rollback), its ownership at capture time, and a full capture of
    /// every component on it. The prototype link, replication scope, stasis
    /// membership, view binding, event queues, RNG state, and system-internal
    /// state are outside the snapshot contract (see the store documentation).
    /// </summary>
    public struct EntitySnapshot
    {
        public EntityRef Ref;
        public EEntityOwnership Ownership;
        public CapturedComponent[] Components;
    }
}
