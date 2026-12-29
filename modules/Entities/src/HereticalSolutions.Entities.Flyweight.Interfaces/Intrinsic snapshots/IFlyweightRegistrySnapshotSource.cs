namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Snapshot participation of an intrinsic registry: capture the registry's
	/// complete semantic state, validate a captured snapshot against the live
	/// registry before any write, restore a validated snapshot, hold retention
	/// leases on a snapshot's declared records, and decode persisted
	/// component-value payloads through the registry's own component
	/// registrations. A registry snapshot restores into the registry instance
	/// that captured it (the epoch check), and a restore never substitutes
	/// defaults or resolves against "latest by definition name": a missing
	/// record, a content-hash mismatch, a catalog incompatibility, or an
	/// unresolvable declaration fails validation honestly before anything is
	/// written. Operational state (live reference counts, outstanding leases,
	/// table row indices) is not semantic: a restore invalidates every
	/// pre-restore lease, and bindings plus snapshot retention re-acquire
	/// their leases after the restore transaction.
	/// </summary>
	public interface IFlyweightRegistrySnapshotSource
	{
		/// <summary>
		/// The issuing registry's epoch (its stable instance identity), used to
		/// pair captured registry snapshots with this source.
		/// </summary>
		uint GetRegistryEpoch();

		/// <summary>
		/// Capture the registry's complete semantic state: the component
		/// catalog, every published record with its exact definition, revision,
		/// component values, and pinned content hash, and the allocator state.
		/// Capture does not alter the logical simulation state.
		/// </summary>
		IntrinsicRegistrySnapshot CaptureSnapshot();

		/// <summary>
		/// Validate a captured snapshot against this registry without writing
		/// anything: schema version, registry epoch (catalog identity), catalog
		/// compatibility (every captured registration exists identically),
		/// every record's pinned content hash recomputed from its captured
		/// component values, allocator sanity (slots, generations, and free
		/// slots cannot alias live or stale references), and component
		/// ownership/domain agreement. A missing record, a hash mismatch, or
		/// any incompatibility returns false with the honest reason.
		/// </summary>
		bool TryValidateSnapshot(in IntrinsicRegistrySnapshot snapshot, out string failureReason);

		/// <summary>
		/// Restore a captured snapshot: the full validation runs first and any
		/// failure writes nothing; on success the registry state is rebuilt
		/// exactly — every record materialized at its captured slot with its
		/// captured generation, the allocator state restored so pre-restore
		/// stale references keep failing generation validation, and operational
		/// lease state reset (every pre-restore lease invalidated; bindings and
		/// snapshot retention re-acquire after the transaction).
		/// </summary>
		bool TryRestoreSnapshot(in IntrinsicRegistrySnapshot snapshot, out string failureReason);

		/// <summary>
		/// Acquire one retention lease per declared record of the snapshot, so
		/// the records cannot be retired while the snapshot holds them. The
		/// acquisition is all-or-nothing: every declared record must resolve in
		/// the live registry, otherwise nothing is leased and the honest reason
		/// is returned. Released through the leases' own registry handles.
		/// </summary>
		bool TryAcquireSnapshotLeases(in IntrinsicRegistrySnapshot snapshot, out IntrinsicLease[] leases, out string failureReason);

		/// <summary>
		/// Decode persisted component-value payloads into a freshly
		/// materialized snapshot's record component values, resolving every
		/// component schema id through this registry's own component
		/// registrations. An unresolvable component, a shape mismatch, or a
		/// decoding failure returns false with the honest reason.
		/// </summary>
		bool TryDecodeSnapshotRecords(in IntrinsicRegistrySnapshot snapshot, string encodedComponentValues, out string failureReason);
	}
}