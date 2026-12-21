using System;
using System.Collections.Generic;
using System.Reflection;

using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// One-way authority-to-projection synchronization bridge. Mirrors the
	/// declared component types from a source (authority) entity manager into
	/// a target (projection) entity manager: a projection entity is created
	/// for each new authority, declared component values are copied
	/// single-directionally on every pass, and projections are removed when
	/// the authority is cleaned up or loses its required marker component.
	///
	/// Drive it once per frame from the synchronization stage of your update
	/// pipeline. <see cref="Sync"/> re-copies every listed component type on
	/// every pass — the declared full-copy path, used for initial projection
	/// and as the fallback whenever change observations are unavailable.
	/// <see cref="SyncChanges"/> is the additive change-driven path: it
	/// consumes change records from an <see cref="EntityChangeTracker"/> over
	/// the source manager and copies only the recorded components of the
	/// recorded entities, then runs the same lifecycle cleanup pass. The
	/// bridge remains the copy engine in both paths: records say what changed;
	/// the bridge re-reads current values and applies its declared copy
	/// policy. This is documented, bounded duplication, not shared state.
	///
	/// Mappings are keyed by each authority's full entity reference (slot id,
	/// generation, and world), so a recycled authority slot can never inherit
	/// a stale projection and references from another world can never alias
	/// into a mapping.
	///
	/// Single-threaded contract: Sync and SyncChanges must be called from one
	/// thread and must not be reentrant; a reentrant call throws
	/// InvalidOperationException. The bridge is not thread-safe and makes no
	/// concurrency guarantee.
	/// </summary>
	public sealed class WorldBridge
	{
		private readonly IEntityManager source;

		private readonly IEntityManager target;

		private readonly IReadOnlyList<Type> mirroredComponentTypes;

		private readonly Dictionary<EntityRef, EntityRef> projections =
			new Dictionary<EntityRef, EntityRef>();

		private readonly Dictionary<Type, Func<object, object>> copyTranslators =
			new Dictionary<Type, Func<object, object>>();

		private readonly HashSet<Type> shareableComponents = new HashSet<Type>();

		private readonly HashSet<Type> entityRefCarryingTypes = new HashSet<Type>();

		private readonly List<EntityRef> cleanupBuffer = new List<EntityRef>();

		private bool syncInProgress;

		/// <summary>
		/// Optional marker: when set, only source entities having this component
		/// type are mirrored (e.g. render intents). Null = mirror everything.
		/// </summary>
		private readonly Type markerComponentType;

		public WorldBridge(
			IEntityManager source,
			IEntityManager target,
			IReadOnlyList<Type> mirroredComponentTypes,
			Type markerComponentType = null)
		{
			this.source = source ?? throw new ArgumentNullException(nameof(source));
			this.target = target ?? throw new ArgumentNullException(nameof(target));
			this.mirroredComponentTypes = mirroredComponentTypes
				?? throw new ArgumentNullException(nameof(mirroredComponentTypes));
			this.markerComponentType = markerComponentType;

			foreach (var componentType in mirroredComponentTypes)
			{
				if (componentType != null && ContainsEntityRefField(componentType))
					entityRefCarryingTypes.Add(componentType);
			}
		}

		public IEntityManager Source => source;

		public IEntityManager Target => target;

		/// <summary>
		/// Authority full reference to projection full reference mapping
		/// (read-only). Keys and values are the full references (slot id,
		/// generation, and world) issued by the respective managers.
		/// </summary>
		public IReadOnlyDictionary<EntityRef, EntityRef> Projections => projections;

		/// <summary>
		/// Registers the copy function for a mirrored component type. The
		/// function receives the source component value and must return the
		/// value to project — a fresh, isolated instance for mutable types;
		/// a translator that returns null throws during Sync. A registered
		/// translator takes precedence over <see cref="AllowSharedComponent"/>.
		///
		/// Use this seam for component types that embed entity references:
		/// the translator is the only place where embedded references may be
		/// translated or rejected, because the bridge never interprets them.
		/// Component types containing entity reference fields require a
		/// registered translator before Sync — an explicit shareable
		/// declaration does not bypass this; otherwise Sync throws
		/// InvalidOperationException. Other reference-type mirrored components
		/// require a registered translator or a shareable declaration;
		/// otherwise Sync throws InvalidOperationException.
		/// </summary>
		public void RegisterCopyTranslator(Type componentType, Func<object, object> copy)
		{
			if (componentType == null)
				throw new ArgumentNullException(nameof(componentType));

			if (copy == null)
				throw new ArgumentNullException(nameof(copy));

			copyTranslators[componentType] = copy;
		}

		/// <summary>
		/// Declares a mirrored component type immutable/shareable: its value
		/// is copied by reference and shared between authority and projection.
		/// Only declare types whose instances are safe to share across
		/// worlds; mutations through either manager become visible on both.
		/// </summary>
		public void AllowSharedComponent(Type componentType)
		{
			if (componentType == null)
				throw new ArgumentNullException(nameof(componentType));

			shareableComponents.Add(componentType);
		}

		/// <summary>
		/// Looks up the projection for an authority by exact full reference
		/// (slot id, generation, and world). References that differ in
		/// generation or world — including world-agnostic (-1) and
		/// recycled-slot references — never match a mapping.
		/// </summary>
		public bool TryGetProjection(EntityRef authority, out EntityRef projection)
		{
			return projections.TryGetValue(authority, out projection);
		}

		/// <summary>
		/// Removes one authority-to-projection mapping and despawns its
		/// projection through the target manager. Idempotent: when the
		/// authority reference has no mapping (already removed, or never
		/// projected), this is a false that changes nothing. The mapping is
		/// keyed by the full generation-safe authority reference, so a
		/// recycled authority slot can never remove a replacement projection.
		/// This is the lifecycle cleanup seam: when a universe despawns the
		/// authority through its registered projection path, the next
		/// <see cref="Sync"/> pass has nothing left to clean for that
		/// authority. The bridge remains the copy engine — removal only
		/// destroys and unmaps; it never copies.
		/// </summary>
		public bool TryRemoveProjection(EntityRef authority)
		{
			if (!projections.TryGetValue(authority, out var projectionRef))
				return false;

			target.TryDespawn(projectionRef);
			projections.Remove(authority);
			return true;
		}

		/// <summary>
		/// One synchronization pass, then cleanup. Call once per frame from
		/// the synchronization stage; single-threaded and non-reentrant.
		///
		/// Forward pass: for every live authority entity, create or reuse its
		/// projection, reconcile a lost or natively destroyed projection by
		/// spawning a fresh one, copy each declared component type (adding,
		/// replacing, or removing on the projection to match the authority),
		/// and despawn the projection when a required marker component is
		/// absent.
		///
		/// Cleanup pass: despawn and unmap projections whose authority
		/// reference no longer resolves or is no longer natively alive.
		/// Cleanup re-validates each mapping before despawning, so a stale
		/// entry can never destroy a replacement projection.
		/// </summary>
		public void Sync()
		{
			if (syncInProgress)
				throw new InvalidOperationException(
					"Sync is already in progress on this bridge. Sync must be called " +
					"from a single thread and must not be reentrant; complete the " +
					"current pass before calling Sync again.");

			syncInProgress = true;

			try
			{
				SyncForward();
				SyncCleanup();
			}
			finally
			{
				syncInProgress = false;
			}
		}

		/// <summary>
		/// One change-driven synchronization pass, then the same cleanup pass
		/// <see cref="Sync"/> runs. Drains the tracker's pending change
		/// records and applies them: spawn records project the authority with
		/// a full copy of the mirrored components (initial-sync semantics for
		/// that entity), despawn records remove the projection, and component
		/// records copy the recorded component's current value (added and
		/// changed records converge to add-or-replace; removal records remove
		/// the component from the projection). Records for component types the
		/// bridge does not mirror are ignored; records whose authority cannot
		/// be resolved, or whose world does not match this bridge's source,
		/// are ignored — lifecycle reconciliation stays with the cleanup pass.
		/// <para>
		/// Draining consumes the records: each record is applied exactly once
		/// per pass. An interrupted pass — a contract-violating reentrant call
		/// — consumes the drained records without applying them; after fixing
		/// the violation, re-drive with <see cref="Sync"/> to resynchronize.
		/// The tracker must observe this bridge's source manager; a tracker
		/// over another manager throws. <see cref="Sync"/> remains the declared
		/// full-copy path: use it for initial projection, after tracking gaps,
		/// or whenever change observations are unavailable.
		/// </para>
		/// </summary>
		public void SyncChanges(EntityChangeTracker tracker)
		{
			if (tracker == null)
				throw new ArgumentNullException(nameof(tracker));

			if (!ReferenceEquals(tracker.Manager, source))
				throw new InvalidOperationException(
					"The change tracker observes a different manager than this " +
					"bridge's source. Construct the tracker over the bridge's source " +
					"manager.");

			if (syncInProgress)
				throw new InvalidOperationException(
					"Sync is already in progress on this bridge. Sync and SyncChanges " +
					"must be called from a single thread and must not be reentrant; " +
					"complete the current pass before calling either again.");

			syncInProgress = true;

			try
			{
				var records = tracker.DrainChanges();
				ApplyChangeRecords(records);
				SyncCleanup();
			}
			finally
			{
				syncInProgress = false;
			}
		}

		private void ApplyChangeRecords(IReadOnlyList<EntityChangeRecord> records)
		{
			foreach (var record in records)
			{
				// Mappings are keyed by exact full references: a record naming
				// another world (or the world-agnostic sentinel) never maps.
				if (record.Entity.WorldId != source.WorldId)
					continue;

				switch (record.Kind)
				{
					case EEntityChangeKind.EntitySpawned:
						ApplySpawnRecord(record.Entity);
						break;
					case EEntityChangeKind.EntityDespawned:
						TryRemoveProjection(record.Entity);
						break;
					case EEntityChangeKind.ComponentAdded:
					case EEntityChangeKind.ComponentChanged:
						ApplyComponentUpdateRecord(record);
						break;
					case EEntityChangeKind.ComponentRemoved:
						ApplyComponentRemovalRecord(record);
						break;
				}
			}
		}

		private void ApplySpawnRecord(EntityRef authorityRef)
		{
			if (!IsAuthorityUsable(authorityRef))
				return;

			if (markerComponentType != null && !HasMarkerComponent(authorityRef))
				return;

			EntityRef projectionRef;

			if (!projections.TryGetValue(authorityRef, out projectionRef))
			{
				if (!SpawnProjection(out projectionRef))
					return;

				projections[authorityRef] = projectionRef;
			}
			else if (!IsProjectionUsable(projectionRef))
			{
				// The mapped projection is lost or natively destroyed: reconcile
				// by re-projecting, exactly as the full-copy forward pass does.
				target.TryDespawn(projectionRef);
				projections.Remove(authorityRef);

				if (!SpawnProjection(out projectionRef))
					return;

				projections[authorityRef] = projectionRef;
			}

			if (!target.TryGetEntity(projectionRef, out var projection) || !projection.IsAlive)
				return;

			if (!source.TryGetEntity(authorityRef, out var authority) || !authority.IsAlive)
				return;

			if (authority is IReadOnlyEntityWithComponents sourceComponents
				&& projection is IEntityWithComponents targetComponents)
				CopyComponents(sourceComponents, targetComponents);
		}

		private void ApplyComponentUpdateRecord(EntityChangeRecord record)
		{
			if (record.ComponentType == null || !IsMirrored(record.ComponentType))
				return;

			if (!IsAuthorityUsable(record.Entity))
				return;

			if (markerComponentType != null)
			{
				if (!HasMarkerComponent(record.Entity))
				{
					// Marker lost: destroy-projection policy, identical to Sync.
					if (projections.TryGetValue(record.Entity, out var markedProjection))
					{
						target.TryDespawn(markedProjection);
						projections.Remove(record.Entity);
					}

					return;
				}
			}

			EntityRef projectionRef;

			if (!projections.TryGetValue(record.Entity, out projectionRef))
			{
				// The bridge has not projected this authority (tracking started
				// mid-life, or the projection was cleaned): project it with the
				// full initial-sync copy, which inherently includes the recorded
				// change.
				ApplySpawnRecord(record.Entity);
				return;
			}

			if (!IsProjectionUsable(projectionRef))
			{
				target.TryDespawn(projectionRef);
				projections.Remove(record.Entity);

				// Re-project with the initial-sync copy rather than writing a
				// single component into a reconciled projection.
				ApplySpawnRecord(record.Entity);
				return;
			}

			if (!target.TryGetEntity(projectionRef, out var projection) || !projection.IsAlive)
				return;

			if (!source.TryGetEntity(record.Entity, out var authority) || !authority.IsAlive)
				return;

			if (!(authority is IReadOnlyEntityWithComponents sourceComponents)
				|| !(projection is IEntityWithComponents targetComponents))
				return;

			// The record says what changed; the bridge re-reads the current
			// value and applies the declared copy policy. Added and changed
			// records converge to the same add-or-replace application.
			if (sourceComponents.TryGetComponent(record.ComponentType, out var value))
			{
				var projected = ProjectValue(record.ComponentType, value);

				if (targetComponents.HasComponent(record.ComponentType))
					targetComponents.TryReplaceComponent(record.ComponentType, projected);
				else
					targetComponents.TryAddComponent(record.ComponentType, projected);
			}
			else if (targetComponents.HasComponent(record.ComponentType))
			{
				// The authority no longer carries the recorded component (it
				// changed between record and application): converge to truth.
				targetComponents.TryRemoveComponent(record.ComponentType);
			}
		}

		private void ApplyComponentRemovalRecord(EntityChangeRecord record)
		{
			if (record.ComponentType == null || !IsMirrored(record.ComponentType))
				return;

			if (!projections.TryGetValue(record.Entity, out var projectionRef))
				return;

			if (!IsProjectionUsable(projectionRef))
				return;

			if (target.TryGetEntity(projectionRef, out var projection)
				&& projection.IsAlive
				&& projection is IEntityWithComponents targetComponents
				&& targetComponents.HasComponent(record.ComponentType))
			{
				targetComponents.TryRemoveComponent(record.ComponentType);
			}
		}

		private bool IsMirrored(Type componentType)
		{
			foreach (var mirrored in mirroredComponentTypes)
			{
				if (mirrored == componentType)
					return true;
			}

			return false;
		}

		private bool HasMarkerComponent(EntityRef authorityRef)
		{
			return source.TryGetEntity(authorityRef, out var authority)
				&& authority.IsAlive
				&& authority is IReadOnlyEntityWithComponents components
				&& components.HasComponent(markerComponentType);
		}

		private void SyncForward()
		{
			foreach (var authority in source.AllEntities)
			{
				var authorityRef = authority.Ref;

				if (!authority.IsAlive)
					continue;

				if (markerComponentType != null)
				{
					if (!(authority is IReadOnlyEntityWithComponents markerCheck)
						|| !markerCheck.HasComponent(markerComponentType))
					{
						// Marker lost: destroy-projection policy. The projection is
						// despawned and unmapped; re-adding the marker creates a fresh
						// projection on a later pass.
						if (projections.TryGetValue(authorityRef, out var markedProjection))
						{
							target.TryDespawn(markedProjection);
							projections.Remove(authorityRef);
						}

						continue;
					}
				}

				EntityRef projectionRef;

				if (!projections.TryGetValue(authorityRef, out projectionRef))
				{
					if (!SpawnProjection(out projectionRef))
						continue;

					projections[authorityRef] = projectionRef;
				}
				else if (!IsProjectionUsable(projectionRef))
				{
					// Target lost (registration removed or natively destroyed):
					// reconcile by re-projecting. The stale projection slot is
					// recycled best-effort; the stale reference is never written
					// through, and a slot reused by an unrelated entity is never
					// touched because its generation no longer validates.
					target.TryDespawn(projectionRef);
					projections.Remove(authorityRef);

					if (!SpawnProjection(out projectionRef))
						continue;

					projections[authorityRef] = projectionRef;
				}

				if (!target.TryGetEntity(projectionRef, out var projection)
					|| !projection.IsAlive)
					continue;

				if (authority is IReadOnlyEntityWithComponents sourceComponents
					&& projection is IEntityWithComponents targetComponents)
					CopyComponents(sourceComponents, targetComponents);
			}
		}

		private void SyncCleanup()
		{
			cleanupBuffer.Clear();

			foreach (var pair in projections)
			{
				if (!IsAuthorityUsable(pair.Key))
					cleanupBuffer.Add(pair.Key);
			}

			foreach (var authorityRef in cleanupBuffer)
			{
				// Re-validate the mapping before despawning: despawn exactly the
				// projection the current mapping claims, and only if the entry
				// still exists. A stale cleanup is then a no-op instead of a
				// destruction of a replacement projection.
				if (projections.TryGetValue(authorityRef, out var projectionRef))
				{
					target.TryDespawn(projectionRef);
					projections.Remove(authorityRef);
				}
			}

			cleanupBuffer.Clear();
		}

		private bool IsProjectionUsable(EntityRef projectionRef)
		{
			return projectionRef.IsValid
				&& projectionRef.WorldId == target.WorldId
				&& target.TryGetEntity(projectionRef, out var descriptor)
				&& descriptor.IsAlive;
		}

		private bool IsAuthorityUsable(EntityRef authorityRef)
		{
			return authorityRef.IsValid
				&& authorityRef.WorldId == source.WorldId
				&& source.TryGetEntity(authorityRef, out var descriptor)
				&& descriptor.IsAlive;
		}

		private bool SpawnProjection(out EntityRef projectionRef)
		{
			projectionRef = EntityRef.None;

			if (!target.TrySpawn(new SpawnRequest(), out var descriptor, out _))
				return false;

			projectionRef = descriptor.Ref;
			return true;
		}

		private void CopyComponents(
			IReadOnlyEntityWithComponents sourceComponents,
			IEntityWithComponents targetComponents)
		{
			foreach (var componentType in mirroredComponentTypes)
			{
				if (sourceComponents.TryGetComponent(componentType, out var value))
				{
					var projected = ProjectValue(componentType, value);

					if (targetComponents.HasComponent(componentType))
						targetComponents.TryReplaceComponent(componentType, projected);
					else
						targetComponents.TryAddComponent(componentType, projected);
				}
				else if (targetComponents.HasComponent(componentType))
				{
					// The authority no longer carries a mirrored type: remove it
					// from the projection within the same synchronization pass.
					targetComponents.TryRemoveComponent(componentType);
				}
			}
		}

		private object ProjectValue(Type componentType, object value)
		{
			if (copyTranslators.TryGetValue(componentType, out var copy))
			{
				var projected = copy(value);

				if (projected == null)
					throw new InvalidOperationException(
						$"The copy translator registered for component type " +
						$"'{componentType.Name}' returned null; it must return the " +
						$"component value to project.");

				return projected;
			}

			if (entityRefCarryingTypes.Contains(componentType))
				throw new InvalidOperationException(
					$"Component type '{componentType.Name}' contains an entity " +
					$"reference field. Embedded entity references are not translated " +
					$"automatically: register a copy translator with " +
					$"RegisterCopyTranslator that translates or rejects them before " +
					$"synchronizing this type.");

			if (shareableComponents.Contains(componentType))
				return value;

			if (componentType == typeof(string) || componentType.IsValueType)
				return value;

			throw new InvalidOperationException(
				$"Component type '{componentType.Name}' is a reference type without " +
				$"a declared copy policy. Register a copy translator with " +
				$"RegisterCopyTranslator, or declare the type immutable/shareable " +
				$"with AllowSharedComponent, before synchronizing it.");
		}

		private static bool ContainsEntityRefField(Type componentType)
		{
			foreach (var field in componentType.GetFields(
				BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (field.FieldType == typeof(EntityRef))
					return true;
			}

			return false;
		}
	}
}
