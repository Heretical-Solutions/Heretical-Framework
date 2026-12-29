using System;
using System.Collections.Generic;

using HereticalSolutions.Entities.Snapshots;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// Declared change-tracking observation over one domain entity manager.
	/// The tracker produces <see cref="EntityChangeRecord"/> observations under
	/// its construction-time policy: explicit recording at write sites,
	/// tracker-issued tracked descriptors for system-declared writes, or
	/// snapshot comparison. Each policy fits a different workload; a tracker
	/// rejects the recording mechanisms of other policies, so the declared
	/// selection is enforced.
	/// <para>
	/// Structural state and value changes are distinguished: entity-level
	/// records (spawned, despawned) and component structural records (added,
	/// removed) carry per-entity structural versions that advance only on
	/// structural records; component-written records never advance them.
	/// Consumers read structural versions to detect membership changes
	/// independently of value writes.
	/// </para>
	/// <para>
	/// Records accumulate in a pending buffer and drain in sequence order
	/// (<see cref="DrainChanges"/>). A consumer that never drains grows the
	/// buffer without bound: drain every phase, or reset the tracker. The
	/// tracker never carries component payloads — records tell consumers WHAT
	/// changed; consumers re-read current values from authoritative storage.
	/// </para>
	/// <para>
	/// Snapshot interaction: the tracker observes state and never writes it,
	/// so capture and restore are unaffected by its presence. Restoring rolls
	/// state back, which makes pre-restore records describe mutations that no
	/// longer exist: after a restore, reset the tracker (<see cref="Reset"/>)
	/// or re-synchronize (<see cref="SynchronizeStructuralState"/>) so later
	/// records describe the restored state. The sequence never resets within a
	/// tracker's lifetime, so post-restore records never repeat a sequence.
	/// </para>
	/// <para>
	/// Single-threaded contract: the tracker is not thread-safe. Drive it and
	/// drain it from one thread, consistent with the entity manager and the
	/// projection bridge.
	/// </para>
	/// </summary>
	public sealed class EntityChangeTracker
	{
		private const int WorldAgnosticWorldId = -1;

		private readonly IEntityManager manager;

		private readonly EEntityChangeTrackingPolicy policy;

		private readonly List<EntityChangeRecord> pendingChanges = new List<EntityChangeRecord>();

		private readonly Dictionary<EntityRef, long> structuralVersions = new Dictionary<EntityRef, long>();

		private readonly List<EntityRef> synchronizationBuffer = new List<EntityRef>();

		private long sequence;

		public EntityChangeTracker(IEntityManager manager, EEntityChangeTrackingPolicy policy)
		{
			this.manager = manager ?? throw new ArgumentNullException(nameof(manager));

			if (!Enum.IsDefined(typeof(EEntityChangeTrackingPolicy), policy))
				throw new ArgumentOutOfRangeException(nameof(policy), "Unknown change-tracking policy.");

			this.policy = policy;
		}

		/// <summary>The manager whose storage this tracker observes.</summary>
		public IEntityManager Manager => manager;

		/// <summary>The recording mechanism selected at construction.</summary>
		public EEntityChangeTrackingPolicy Policy => policy;

		/// <summary>Number of records waiting in the pending buffer.</summary>
		public int PendingChangeCount => pendingChanges.Count;

		#region ExplicitRecording policy

		/// <summary>
		/// Records that <paramref name="entity"/> came into existence. The
		/// entity must be live in the manager's world; the record starts the
		/// entity's structural version at 1.
		/// </summary>
		public bool RecordEntitySpawned(EntityRef entity)
		{
			RequirePolicy(EEntityChangeTrackingPolicy.ExplicitRecording);

			if (!MatchesManagerWorld(entity) || !manager.HasEntity(entity))
				return false;

			StampAndTrack(entity, null, EEntityChangeKind.EntitySpawned);
			structuralVersions[entity] = 1;
			return true;
		}

		/// <summary>
		/// Records that <paramref name="entity"/> left its domain. Liveness is
		/// not required (the entity is expected to be gone); the reference must
		/// name this manager's world. The entity's structural version entry is
		/// retired with the record.
		/// </summary>
		public bool RecordEntityDespawned(EntityRef entity)
		{
			RequirePolicy(EEntityChangeTrackingPolicy.ExplicitRecording);

			if (!MatchesManagerWorld(entity))
				return false;

			StampAndTrack(entity, null, EEntityChangeKind.EntityDespawned);
			structuralVersions.Remove(entity);
			return true;
		}

		/// <summary>
		/// Records that component <typeparamref name="T"/> was added to
		/// <paramref name="entity"/>. The entity must be live and must carry
		/// the component, so a record never claims an add that did not happen.
		/// </summary>
		public bool RecordComponentAdded<T>(EntityRef entity)
		{
			RequirePolicy(EEntityChangeTrackingPolicy.ExplicitRecording);

			return RecordComponentState(entity, typeof(T), EEntityChangeKind.ComponentAdded, mustHave: true);
		}

		/// <summary>
		/// Records that component <typeparamref name="T"/> of
		/// <paramref name="entity"/> was written. The entity must be live and
		/// must carry the component. Value records never advance structural
		/// versions.
		/// </summary>
		public bool RecordComponentChanged<T>(EntityRef entity)
		{
			RequirePolicy(EEntityChangeTrackingPolicy.ExplicitRecording);

			return RecordComponentState(entity, typeof(T), EEntityChangeKind.ComponentChanged, mustHave: true);
		}

		/// <summary>
		/// Records that component <typeparamref name="T"/> was removed from
		/// <paramref name="entity"/>. The entity must be live and must no
		/// longer carry the component.
		/// </summary>
		public bool RecordComponentRemoved<T>(EntityRef entity)
		{
			RequirePolicy(EEntityChangeTrackingPolicy.ExplicitRecording);

			return RecordComponentState(entity, typeof(T), EEntityChangeKind.ComponentRemoved, mustHave: false);
		}

		/// <summary>
		/// Records that component <paramref name="componentType"/> changed in
		/// its effective state for <paramref name="entity"/>: the logical
		/// before/after change of flyweight resolution (binding, deviation, and
		/// suppression), not the physical component storage. Use it for
		/// flyweight-bound entities, whose effective component state derives
		/// from intrinsic records and local deviations rather than from local
		/// storage alone: a first override of an inherited value is recorded as
		/// a component change even though the physical operation was an add,
		/// and reverting a suppression to an inherited value is recorded as a
		/// component add even though no local component exists.
		/// <para>
		/// The entity must be live in this manager's world; component presence
		/// is deliberately not validated against local storage, because for a
		/// bound entity physical local presence is not the authority — the
		/// recording caller owns effective-state validation and records only
		/// actual effective changes. Value records never advance structural
		/// versions; structural kinds do.
		/// </para>
		/// </summary>
		public bool RecordEffectiveComponentChange(
			EntityRef entity,
			Type componentType,
			EEntityChangeKind kind)
		{
			RequirePolicy(EEntityChangeTrackingPolicy.ExplicitRecording);

			if (componentType == null)
				throw new ArgumentNullException(nameof(componentType));

			if (kind != EEntityChangeKind.ComponentAdded
				&& kind != EEntityChangeKind.ComponentRemoved
				&& kind != EEntityChangeKind.ComponentChanged)
				throw new ArgumentException(
					$"Effective component changes must name a component kind; '{kind}' is not one.",
					nameof(kind));

			if (!MatchesManagerWorld(entity) || !manager.HasEntity(entity))
				return false;

			if (!manager.TryGetEntity(entity, out _))
				return false;

			StampAndTrack(entity, componentType, kind);

			if (kind != EEntityChangeKind.ComponentChanged)
				AdvanceStructuralVersion(entity);

			return true;
		}

		private bool RecordComponentState(
			EntityRef entity,
			Type componentType,
			EEntityChangeKind kind,
			bool mustHave)
		{
			if (!MatchesManagerWorld(entity) || !manager.HasEntity(entity))
				return false;

			if (!manager.TryGetEntity(entity, out var descriptor)
				|| !(descriptor is IEntityWithComponents components))
				return false;

			bool has = components.HasComponent(componentType);
			if (has != mustHave)
				return false;

			StampAndTrack(entity, componentType, kind);

			if (kind != EEntityChangeKind.ComponentChanged)
				AdvanceStructuralVersion(entity);

			return true;
		}

		#endregion

		#region SystemDeclaredWrites policy

		/// <summary>
		/// Obtains a tracked descriptor for <paramref name="entity"/>: reads
		/// pass through to the manager's descriptor, and every successful
		/// component write through the wrapper is recorded automatically.
		/// <para>
		/// Use the wrapper within the phase it was obtained: descriptors are
		/// pooled and rebindable, so a wrapper must not outlive the entity's
		/// registration. Re-obtain after structural changes. Each request
		/// allocates one wrapper.
		/// </para>
		/// </summary>
		public bool TryGetTrackedEntity(EntityRef entity, out TrackedEntityDescriptor tracked)
		{
			RequirePolicy(EEntityChangeTrackingPolicy.SystemDeclaredWrites);

			tracked = null;

			if (!manager.TryGetEntity(entity, out var descriptor))
				return false;

			if (!(descriptor is IEntityWithComponents))
				return false;

			tracked = new TrackedEntityDescriptor(descriptor, this);
			return true;
		}

		#endregion

		#region SnapshotComparison policy

		/// <summary>
		/// Diffs two world snapshots of this manager's world and records the
		/// differences: entities present only in <paramref name="after"/> are
		/// recorded as spawned, entities present only in
		/// <paramref name="before"/> as despawned, and per-entity component
		/// sets as added, removed, or changed. Value comparison uses
		/// <paramref name="componentComparer"/> or boxed default equality:
		/// value-type components compare by value; reference-type components
		/// compare by reference unless the comparer is value-aware, so
		/// differently isolated reference values can produce false change
		/// records. Both snapshots must name this manager's world.
		/// </summary>
		public bool CollectChanges(
			WorldSnapshot before,
			WorldSnapshot after,
			IEqualityComparer<object> componentComparer = null)
		{
			RequirePolicy(EEntityChangeTrackingPolicy.SnapshotComparison);

			if (before == null || after == null)
				return false;

			if (before.WorldId != manager.WorldId || after.WorldId != manager.WorldId)
				return false;

			var diffs = SnapshotChangeDiff.Collect(before, after, componentComparer);

			foreach (var diff in diffs)
			{
				StampAndTrack(diff.Entity, diff.ComponentType, diff.Kind);

				switch (diff.Kind)
				{
					case EEntityChangeKind.EntitySpawned:
						structuralVersions[diff.Entity] = 1;
						break;
					case EEntityChangeKind.EntityDespawned:
						structuralVersions.Remove(diff.Entity);
						break;
					case EEntityChangeKind.ComponentAdded:
					case EEntityChangeKind.ComponentRemoved:
						AdvanceStructuralVersion(diff.Entity);
						break;
				}
			}

			return true;
		}

		#endregion

		#region Policy-independent machinery

		/// <summary>
		/// Removes and returns every pending record in sequence order. An
		/// empty buffer yields a shared empty list. Each drain allocates the
		/// returned array when records exist.
		/// </summary>
		public IReadOnlyList<EntityChangeRecord> DrainChanges()
		{
			if (pendingChanges.Count == 0)
				return Array.Empty<EntityChangeRecord>();

			var drained = pendingChanges.ToArray();
			pendingChanges.Clear();
			return drained;
		}

		/// <summary>
		/// The entity's structural version: 1 when its lifetime began
		/// (spawned record), advanced by each structural record (component
		/// added or removed), never advanced by value records. Retired when
		/// the entity's despawn is recorded or synchronized. Returns false for
		/// unknown or retired references.
		/// </summary>
		public bool TryGetStructuralVersion(EntityRef entity, out long version)
		{
			return structuralVersions.TryGetValue(entity, out version);
		}

		/// <summary>
		/// Observes the manager registry and records structural differences
		/// against the tracker's known set: live entities the tracker does not
		/// know are recorded as spawned; known entities that are no longer
		/// registered (despawned through the manager) or no longer natively
		/// alive (destroyed outside the manager, including stasis) are
		/// recorded as despawned. From an empty baseline the first
		/// synchronization records every live entity as spawned. The order of
		/// records within one synchronization is registry order; the sequence
		/// defines the canonical order.
		/// </summary>
		public void SynchronizeStructuralState()
		{
			synchronizationBuffer.Clear();

			foreach (var reference in manager.AllRefs)
			{
				bool known = structuralVersions.ContainsKey(reference);
				bool live = manager.HasEntity(reference);

				if (live && !known)
				{
					StampAndTrack(reference, null, EEntityChangeKind.EntitySpawned);
					structuralVersions[reference] = 1;
				}
				else if (!live && known)
				{
					// Registered but natively dead (destroyed outside the
					// manager, or stasis-retired): structurally gone.
					StampAndTrack(reference, null, EEntityChangeKind.EntityDespawned);
					structuralVersions.Remove(reference);
					synchronizationBuffer.Add(reference);
				}
			}

			// Known references the registry no longer enumerates: despawned
			// through the manager (registration removed, generation advanced).
			synchronizationBuffer.AddRange(structuralVersions.Keys);

			for (int i = 0; i < synchronizationBuffer.Count; i++)
			{
				var reference = synchronizationBuffer[i];

				if (!structuralVersions.ContainsKey(reference))
					continue;

				if (!manager.IsRegistered(reference))
				{
					StampAndTrack(reference, null, EEntityChangeKind.EntityDespawned);
					structuralVersions.Remove(reference);
				}
			}

			synchronizationBuffer.Clear();
		}

		/// <summary>
		/// Rebases the tracker's observation state: the pending buffer and the
		/// structural versions are cleared, so no pre-reset record can be
		/// replayed against rolled-back state. Call after a snapshot restore
		/// (or re-synchronize afterwards) so later records describe the
		/// restored state. The sequence continues from its current value and
		/// never repeats.
		/// </summary>
		public void Reset()
		{
			pendingChanges.Clear();
			structuralVersions.Clear();
		}

		#endregion

		private void RequirePolicy(EEntityChangeTrackingPolicy required)
		{
			if (policy != required)
			{
				throw new InvalidOperationException(
					$"The tracker was constructed for the '{policy}' policy; this operation " +
					$"belongs to the '{required}' policy. Select the policy that matches the " +
					$"workload's write path at construction.");
			}
		}

		private bool MatchesManagerWorld(EntityRef entity)
		{
			return entity.IsValid
				&& (entity.WorldId == manager.WorldId || entity.WorldId == WorldAgnosticWorldId);
		}

		private void AdvanceStructuralVersion(EntityRef entity)
		{
			if (structuralVersions.TryGetValue(entity, out long version))
				structuralVersions[entity] = version + 1;
			else
				structuralVersions[entity] = 1;
		}

		private void StampAndTrack(EntityRef entity, Type componentType, EEntityChangeKind kind)
		{
			pendingChanges.Add(new EntityChangeRecord
			{
				Entity = entity,
				ComponentType = componentType,
				Kind = kind,
				Sequence = ++sequence,
			});
		}

		internal void RecordTrackedWrite(EntityRef entity, Type componentType, EEntityChangeKind kind)
		{
			StampAndTrack(entity, componentType, kind);

			if (kind != EEntityChangeKind.ComponentChanged)
				AdvanceStructuralVersion(entity);
		}
	}
}