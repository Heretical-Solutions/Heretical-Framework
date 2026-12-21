namespace HereticalSolutions.Entities.Snapshots
{
    /// <summary>
    /// Ring-buffer store of per-tick world snapshots for one entity manager.
    /// Retains the last <see cref="Capacity"/> captured ticks; older snapshots
    /// are evicted.
    ///
    /// Declared contract (single manager, single-threaded):
    ///
    /// - Capture covers every live entity whose descriptor exposes
    ///   <see cref="IDebuggableEntityDescriptor"/>, with its component values
    ///   under the store's copy policy and its ownership. Registered entities
    ///   without that facet are recorded as declared exclusions
    ///   (<see cref="WorldSnapshot.ExcludedEntityRefs"/>); natively dead
    ///   registrations are skipped (restore reconciles them).
    /// - Capture must run at a quiescent phase — after the tick's structural
    ///   changes and input application complete, before the next tick begins.
    ///   The store enforces no barrier; concurrent mutation during capture is
    ///   the caller's responsibility.
    /// - Restore is a full reconcile against the snapshot, not an incremental
    ///   no-op: entities the snapshot neither captured nor excluded are
    ///   despawned, missing or natively dead captured entities are respawned
    ///   under their original refs, and component state plus ownership are
    ///   overwritten to match exactly. Restoring the tick that is already
    ///   active is therefore a documented rebuild and is idempotent.
    /// - Restore reports failure honestly: it returns false when any
    ///   component write, ownership write, or despawn during the reconcile
    ///   fails, and it throws when a required respawn fails. A failed restore
    ///   may leave partially reconciled state — the world must not be trusted
    ///   until a subsequent restore or re-sync succeeds.
    /// - Reference-type component values follow the store's copy policy: a
    ///   registered copy translator isolates the value at capture and again at
    ///   restore, an explicit shareable declaration shares by design, and an
    ///   unregistered reference type is rejected (capture throws before the
    ///   snapshot is stored, so a rejected capture never lands in the ring).
    /// </summary>
    public interface ISnapshotStore
    {
        /// <summary>Maximum number of retained ticks.</summary>
        int Capacity { get; }

        /// <summary>The oldest tick still retained. 0 when empty.</summary>
        uint OldestTick { get; }

        /// <summary>The newest captured tick. 0 when empty.</summary>
        uint NewestTick { get; }

        /// <summary>
        /// Capture the current world state at the given tick. Throws when a
        /// reference-type component value has no declared copy policy; the
        /// throw happens before the snapshot is stored, so the ring is left
        /// unchanged.
        /// </summary>
        void Capture(uint tick);

        /// <summary>Fetch a retained snapshot. False when the tick has been evicted.</summary>
        bool TryGet(uint tick, out WorldSnapshot snapshot);

        /// <summary>
        /// Restore the world to the snapshot at the given tick. False when the
        /// tick was evicted or any reconcile step failed; throws when a
        /// required respawn failed. See the interface contract for the
        /// reconcile semantics and the failed-restore caveat.
        /// </summary>
        bool Restore(uint tick);

        /// <summary>Drop all snapshots older than <paramref name="oldestKeepTick"/>.</summary>
        void Prune(uint oldestKeepTick);

        void Clear();
    }
}
