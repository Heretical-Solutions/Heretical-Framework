using System;

using System.Collections.Generic;

using System.Reflection;

using Arch.Core;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// The flyweight binding and deviation surface over one Arch domain manager.
	/// It binds domain entities to exact intrinsic records, resolves effective
	/// component state (deviation → suppression → intrinsic), performs the
	/// deviation/suppression/rebind/materialize/reset write operations, and
	/// reports logical effective changes for replication and projection
	/// consumers.
	/// <para>
	/// One binding per logical entity: an entity carries zero or one
	/// <see cref="FlyweightBinding"/> in its primary owning domain, pinning one
	/// record of this surface's component-ownership domain. An unresolved or
	/// stale record reference is an invalid/pending binding: reads report the
	/// state instead of silently treating every intrinsic component as absent.
	/// </para>
	/// <para>
	/// Bindings retain records: binding acquires a registry lease on the pinned
	/// record and unbinding, rebinding, or losing the binding releases it, so a
	/// bound record is never retired while referenced. Entity destruction
	/// destroys the binding component with the entity; run
	/// <see cref="ReconcileBindings"/> at a structural boundary to release the
	/// leases of destroyed entities or natively removed bindings.
	/// </para>
	/// <para>
	/// Scheduling: binding creation, removal, rebinding, suppression changes,
	/// and the deviation write operations are structural-boundary operations.
	/// Call them at declared structural boundaries (the application's structural
	/// phase or drain), not while enumerating Arch chunks or spans; the backend
	/// exposes no enumeration state, so mid-enumeration calls are a caller
	/// contract violation the surface does not detect. References returned by
	/// <see cref="ReadEffectiveReadonly{T}"/> and
	/// <see cref="GetWritable{T}"/> are valid only within the execution phase in
	/// which they were obtained and must not escape structural mutation, record
	/// retirement, or table relocation.
	/// </para>
	/// <para>
	/// Effective change records: when an
	/// <c>effectiveChangeRecorder</c> is supplied (typically the domain change
	/// tracker's effective-change recording method), every operation emits the
	/// logical before/after effective change — a first override of an inherited
	/// value is reported as a component change, never as a component add, and
	/// rebinding diffs old and new effective presence and values. The surface
	/// does not detect raw Arch/span writes to existing deviation values; a
	/// system processing override values through local spans marks those
	/// deviation values dirty explicitly.
	/// </para>
	/// <para>
	/// Single-consumer: the surface is not thread-safe and shares the registry's
	/// structural-boundary contract. The intrinsic registry stays backend-neutral;
	/// this surface is the Arch-domain binding component, deviation accessors,
	/// and effective resolution.
	/// </para>
	/// <para>
	/// Snapshot participation: the surface captures its resolvable bindings as
	/// declarations (entity reference, exact record reference, binding version,
	/// and suppression state) for the universe snapshot, and rebuilds its
	/// binding retention leases after a registry snapshot restore invalidated
	/// them. Bindings whose record does not resolve hold no declared state and
	/// no lease: they are entity-local state restored with the entity's
	/// component state.
	/// </para>
	/// </summary>
	public sealed partial class FlyweightEntityAccess : IFlyweightBindingSnapshotSource
	{
		/// <summary>
		/// Component ordinals below this capacity are represented in the binding's
		/// inline suppression mask; ordinals at or above it spill into the
		/// binding's spill array.
		/// </summary>
		private const int InlineSuppressionCapacity = 64;

		private readonly IIntrinsicRegistry registry;

		private readonly ArchECSEntityManager manager;

		private readonly World world;

		private readonly string owningDomain;

		private readonly Action<EntityRef, Type, EEntityChangeKind> effectiveChangeRecorder;

		private readonly Dictionary<EntityRef, IntrinsicLease> bindings =
			new Dictionary<EntityRef, IntrinsicLease>();

		private readonly Dictionary<EntityRef, FlyweightSpawnRecipe> recipes =
			new Dictionary<EntityRef, FlyweightSpawnRecipe>();

		private ulong structuralEpoch;

		public FlyweightEntityAccess(
			IIntrinsicRegistry registry,
			ArchECSEntityManager manager,
			string owningDomain,
			Action<EntityRef, Type, EEntityChangeKind> effectiveChangeRecorder = null)
		{
			if (registry == null)
				throw new ArgumentNullException(nameof(registry));

			if (manager == null)
				throw new ArgumentNullException(nameof(manager));

			if (string.IsNullOrWhiteSpace(owningDomain))
				throw new ArgumentException(
					"The flyweight surface's component-ownership domain must be a non-empty, non-whitespace string.",
					nameof(owningDomain));

			this.registry = registry;
			this.manager = manager;
			this.world = manager.World;
			this.owningDomain = owningDomain;
			this.effectiveChangeRecorder = effectiveChangeRecorder;
		}

		#region Binding lifecycle

		/// <summary>
		/// Binds a live, unbound entity of this manager's world to a resolved
		/// record of this surface's component-ownership domain, acquiring a
		/// retention lease on the record and attaching the binding component.
		/// Fails for dead or foreign entities, entities that already carry a
		/// binding (rebind with
		/// <see cref="RebindAndReset"/> instead), records that do not resolve,
		/// and records owned by another domain. An optional spawn recipe is
		/// registered for <see cref="ResetToPrototype"/>.
		/// </summary>
		public bool TryBind(EntityRef entity, IntrinsicRef record, FlyweightSpawnRecipe? recipe = null)
		{
			if (!TryGetBindingContext(entity, out var context))
				return false;

			if (context.State != EFlyweightBindingState.Unbound)
				return false;

			if (!registry.TryResolve(record, out var info))
				return false;

			if (info.OwningDomain != owningDomain)
				return false;

			if (recipe.HasValue && !ValidateRecipe(recipe.Value))
				return false;

			// A stale tracked lease from a natively removed binding must not leak:
			// release it before acquiring the new one.
			ReleaseTrackedBinding(entity);

			var lease = registry.AcquireLease(record);

			var binding = new FlyweightBinding(record, 1, 0UL, null);
			world.Add<FlyweightBinding>(context.NativeEntity, binding);

			bindings[entity] = lease;

			if (recipe.HasValue)
				recipes[entity] = recipe.Value;

			structuralEpoch++;
			return true;
		}

		/// <summary>
		/// Registers the spawn recipe of a live entity for
		/// <see cref="ResetToPrototype"/>. The recipe's record must resolve to
		/// this surface's component-ownership domain; its component types must
		/// not repeat; and every initially suppressed type must be
		/// intrinsic-capable and supplied by the recipe's record. Fails for dead
		/// or foreign entities and invalid recipes.
		/// </summary>
		public bool TryRegisterSpawnRecipe(EntityRef entity, FlyweightSpawnRecipe recipe)
		{
			if (!manager.TryGetEntity(entity, out _))
				return false;

			if (!ValidateRecipe(recipe))
				return false;

			recipes[entity] = recipe;
			return true;
		}

		/// <summary>
		/// Atomically rebinds a validly bound entity to another resolved record
		/// of this surface's domain at this structural boundary: it clears every
		/// intrinsic-capable local deviation and suppression, swaps the
		/// retention lease (the previous record's lease is released, so the old
		/// record becomes retirement-eligible when nothing else references it),
		/// advances the binding version, and emits the effective differences
		/// between the old and new effective state. Preserving deviations across
		/// arbitrary record schemas is a later explicit operation; no hidden
		/// field merge occurs. Fails for dead, unbound, or invalidly bound
		/// entities and records that do not resolve or belong to another domain.
		/// </summary>
		public bool RebindAndReset(EntityRef entity, IntrinsicRef record)
		{
			if (!TryGetBindingContext(entity, out var context))
				return false;

			if (context.State != EFlyweightBindingState.Valid)
				return false;

			if (!registry.TryResolve(record, out var newInfo))
				return false;

			if (newInfo.OwningDomain != owningDomain)
				return false;

			// Acquire before mutating: a lease-overflow contract failure leaves
			// the entity's state untouched.
			var newLease = registry.AcquireLease(record);

			var planned = new List<(Type ComponentType, EEntityChangeKind Kind)>();

			// The rebind target state is clean: the new record's intrinsic
			// values or absence, with no deviations and no suppressions.
			var cleanRecipe = new FlyweightSpawnRecipe(record, null, null);

			var affected = new HashSet<Type>();

			if (registry.TryGetRecordComponentIds(context.Binding.Record, out var oldIds))
			{
				foreach (var componentId in oldIds)
					if (registry.TryGetComponentType(componentId, out var oldType))
						affected.Add(oldType);
			}

			if (registry.TryGetRecordComponentIds(record, out var newIds))
			{
				foreach (var componentId in newIds)
					if (registry.TryGetComponentType(componentId, out var newType))
						affected.Add(newType);
			}

			foreach (var componentType in context.Descriptor.AllComponentTypes)
				if (registry.TryGetComponentId(componentType, out _))
					affected.Add(componentType);

			foreach (var componentType in affected)
				CollectResetDiff(entity, context, context.Binding, cleanRecipe, componentType, planned);

			// Clear every intrinsic-capable local deviation and all suppressions.
			ClearRegisteredLocals(context);

			var rebinding = new FlyweightBinding(record, context.Binding.Version + 1, 0UL, null);
			world.Set<FlyweightBinding>(context.NativeEntity, rebinding);

			ReleaseTrackedBinding(entity);
			bindings[entity] = newLease;

			structuralEpoch++;
			EmitPlanned(entity, planned);
			return true;
		}

		/// <summary>
		/// Copies every effective intrinsic value of a validly bound entity into
		/// local components, removes the binding, releases its retention lease,
		/// and preserves the effective state exactly: suppressed components stay
		/// absent, existing local deviations stay untouched, and ordinary local
		/// components are preserved. The entity then follows ordinary local
		/// semantics; no effective change records are emitted because the
		/// effective component state is unchanged. Fails for dead, unbound, or
		/// invalidly bound entities.
		/// </summary>
		public bool MaterializeAndUnbind(EntityRef entity)
		{
			if (!TryGetBindingContext(entity, out var context))
				return false;

			if (context.State != EFlyweightBindingState.Valid)
				return false;

			if (registry.TryGetRecordComponentIds(context.Binding.Record, out var recordIds))
			{
				foreach (var componentId in recordIds)
				{
					if (!registry.TryGetComponentType(componentId, out var componentType))
						continue;

					if (context.Descriptor.TryGetComponent(componentType, out _))
						continue;

					registry.TryGetComponentOrdinal(componentType, out var ordinal);

					if (IsSuppressed(context.Binding, ordinal))
						continue;

					var intrinsicValue = ReadRecordValueBoxed(componentType, componentId, context.Binding.Record);
					context.Descriptor.TryAddComponent(componentType, intrinsicValue);
				}
			}

			world.Remove<FlyweightBinding>(context.NativeEntity);
			ReleaseTrackedBinding(entity);

			structuralEpoch++;
			return true;
		}

		/// <summary>
		/// The explicitly destructive unbind: removes the binding of a bound
		/// entity without materializing inherited values, releases its retention
		/// lease, and leaves existing local deviations as ordinary local
		/// components. Previously inherited values are dropped and reported as
		/// component removals when the binding was valid; an invalid binding is
		/// removed without records because its effective state cannot be
		/// resolved. The registered spawn recipe is kept, so
		/// <see cref="ResetToPrototype"/> can rebind the entity afterwards.
		/// Fails for dead or unbound entities.
		/// </summary>
		public bool UnbindAndDropDefaults(EntityRef entity)
		{
			if (!TryGetBindingContext(entity, out var context))
				return false;

			if (context.State == EFlyweightBindingState.Unbound)
				return false;

			if (context.State == EFlyweightBindingState.Valid)
			{
				if (registry.TryGetRecordComponentIds(context.Binding.Record, out var recordIds))
				{
					foreach (var componentId in recordIds)
					{
						if (!registry.TryGetComponentType(componentId, out var componentType))
							continue;

						if (context.Descriptor.TryGetComponent(componentType, out _))
							continue;

						registry.TryGetComponentOrdinal(componentType, out var ordinal);

						if (IsSuppressed(context.Binding, ordinal))
							continue;

						// An inherited value is dropped: present -> absent.
						EmitRecord(entity, componentType, EEntityChangeKind.ComponentRemoved);
					}
				}
			}

			world.Remove<FlyweightBinding>(context.NativeEntity);
			ReleaseTrackedBinding(entity);

			structuralEpoch++;
			return true;
		}

		/// <summary>
		/// Reapplies the entity's registered spawn recipe at this structural
		/// boundary: it clears every intrinsic-capable local deviation and
		/// suppression, swaps the retention lease to the recipe's record,
		/// reapplies the recipe's local component defaults and initial deviations,
		/// restores the recipe's initial suppressions, and emits the effective
		/// differences for a validly bound entity. Unregistered local components
		/// are preserved; registered intrinsic-capable local components outside
		/// the recipe are cleared. This is not the same as
		/// <see cref="RevertAllDeviations"/>: reverting returns to the currently
		/// pinned record's intrinsic values, while resetting re-applies the
		/// original spawn recipe. Fails when no recipe is registered, the recipe's
		/// record no longer resolves or belongs to another domain, or the entity
		/// is dead.
		/// </summary>
		public bool ResetToPrototype(EntityRef entity)
		{
			if (!recipes.TryGetValue(entity, out var recipe))
				return false;

			if (!TryGetBindingContext(entity, out var context))
				return false;

			if (!registry.TryResolve(recipe.Record, out var recipeInfo))
				return false;

			if (recipeInfo.OwningDomain != owningDomain)
				return false;

			var newLease = registry.AcquireLease(recipe.Record);

			// Capture the pre-reset state for the effective diff.
			var beforeValid = context.State == EFlyweightBindingState.Valid;
			var beforeBinding = context.Binding;

			var planned = new List<(Type ComponentType, EEntityChangeKind Kind)>();

			if (beforeValid)
			{
				var affected = new HashSet<Type>();

				if (registry.TryGetRecordComponentIds(beforeBinding.Record, out var oldIds))
					foreach (var componentId in oldIds)
						if (registry.TryGetComponentType(componentId, out var t))
							affected.Add(t);

				if (registry.TryGetRecordComponentIds(recipe.Record, out var recipeIds))
					foreach (var componentId in recipeIds)
						if (registry.TryGetComponentType(componentId, out var t))
							affected.Add(t);

				foreach (var componentType in context.Descriptor.AllComponentTypes)
					if (registry.TryGetComponentId(componentType, out _))
						affected.Add(componentType);

				if (recipe.Components != null)
				{
					foreach (var component in recipe.Components)
						if (registry.TryGetComponentId(component.Key, out _))
							affected.Add(component.Key);
				}

				foreach (var componentType in affected)
					CollectResetDiff(entity, context, beforeBinding, recipe, componentType, planned);
			}

			// Ordinary (unregistered) recipe components are reported through
			// their physical component diff regardless of the binding state.
			if (recipe.Components != null)
			{
				foreach (var component in recipe.Components)
				{
					if (registry.TryGetComponentId(component.Key, out _))
						continue;

					var kind = context.Descriptor.TryGetComponent(component.Key, out _)
						? EEntityChangeKind.ComponentChanged
						: EEntityChangeKind.ComponentAdded;

					planned.Add((component.Key, kind));
				}
			}

			// Clear flyweight state, then reapply the recipe.
			ClearRegisteredLocals(context);

			var mask = 0UL;
			var spill = new List<int>();

			if (recipe.InitiallySuppressed != null)
			{
				foreach (var componentType in recipe.InitiallySuppressed)
				{
					registry.TryGetComponentOrdinal(componentType, out var ordinal);

					if (ordinal < InlineSuppressionCapacity)
						mask |= 1UL << ordinal;
					else
						spill.Add(ordinal);
				}
			}

			if (recipe.Components != null)
			{
				foreach (var component in recipe.Components)
				{
					if (context.Descriptor.TryGetComponent(component.Key, out _))
						context.Descriptor.TryReplaceComponent(component.Key, component.Value);
					else
						context.Descriptor.TryAddComponent(component.Key, component.Value);
				}
			}

			var version = context.State == EFlyweightBindingState.Unbound
				? 1u
				: context.Binding.Version + 1;

			var rebinding = new FlyweightBinding(
				recipe.Record,
				version,
				mask,
				spill.Count > 0 ? spill.ToArray() : null);

			if (world.Has<FlyweightBinding>(context.NativeEntity))
				world.Set<FlyweightBinding>(context.NativeEntity, rebinding);
			else
				world.Add<FlyweightBinding>(context.NativeEntity, rebinding);

			ReleaseTrackedBinding(entity);
			bindings[entity] = newLease;

			structuralEpoch++;
			EmitPlanned(entity, planned);
			return true;
		}

		/// <summary>
		/// Reconciles the surface's retention leases at a structural boundary:
		/// every tracked binding whose entity has been destroyed (or destroyed
		/// outside the manager's paths) or whose binding component was removed
		/// natively releases its lease, so its record becomes
		/// retirement-eligible. Registered spawn recipes of destroyed entities
		/// are dropped; recipes of surviving entities are kept. Returns the
		/// number of released bindings.
		/// </summary>
		public int ReconcileBindings()
		{
			var released = 0;
			var tracked = new List<EntityRef>(bindings.Keys);

			foreach (var entity in tracked)
			{
				bool bindingGone = true;

				if (manager.TryGetEntity(entity, out var descriptor)
					&& descriptor is ArchECSEntityDescriptor ecs
					&& ecs.IsAlive
					&& world.Has<FlyweightBinding>(ecs.Entity))
				{
					bindingGone = false;
				}

				if (!bindingGone)
					continue;

				ReleaseTrackedBinding(entity);

				if (!manager.TryGetEntity(entity, out _))
					recipes.Remove(entity);

				released++;
			}

			if (released > 0)
				structuralEpoch++;

			return released;
		}

		#endregion

		#region Reads

		/// <summary>
		/// The entity's binding state: unbound, valid, or invalid (a binding
		/// whose record reference does not resolve — reported rather than
		/// silently treated as absence). Dead or foreign entities report
		/// unbound.
		/// </summary>
		public EFlyweightBindingState GetBindingState(EntityRef entity)
		{
			if (!TryGetBindingContext(entity, out var context))
				return EFlyweightBindingState.Unbound;

			return context.State;
		}

		/// <summary>
		/// Resolves the effective state of one intrinsic-capable component: its
		/// source (none, intrinsic, deviation, local-only, or suppressed), its
		/// effective value, the entity's binding state, and whether the entity
		/// carries the inconsistent native state (a suppression together with a
		/// local value — suppression wins and the inconsistency is reported).
		/// An unresolved or stale record reference reports the invalid binding
		/// state with a default value. Fails only for dead or foreign entities;
		/// a component type that is not intrinsic-capable is a programmer error.
		/// </summary>
		public bool TryResolveEffective<T>(EntityRef entity, out FlyweightEffectiveResult<T> result)
		{
			result = default;

			var componentType = typeof(T);

			if (!registry.TryGetComponentId(componentType, out var componentId))
				throw new ArgumentException(
					$"Component type '{componentType}' is not registered as an intrinsic-capable component.",
					nameof(T));

			if (!TryGetBindingContext(entity, out var context))
				return false;

			if (context.State != EFlyweightBindingState.Valid)
			{
				// An unbound or invalidly bound entity is reported through its
				// binding state; an existing local value is still reported rather
				// than silently dropped, because the effective intrinsic side of
				// an invalid binding cannot be resolved and an unbound entity's
				// local components follow ordinary local semantics.
				bool unboundHasLocal = world.Has<T>(context.NativeEntity);

				result = new FlyweightEffectiveResult<T>(
					unboundHasLocal ? EFlyweightEffectiveSource.LocalOnly : EFlyweightEffectiveSource.None,
					unboundHasLocal ? world.Get<T>(context.NativeEntity) : default,
					context.State,
					false);
				return true;
			}

			registry.TryGetComponentOrdinal(componentType, out var ordinal);

			bool hasLocal = world.Has<T>(context.NativeEntity);
			bool isSuppressed = IsSuppressed(context.Binding, ordinal);
			bool recordSupplies = registry.TryGetComponent<T>(context.Binding.Record, componentId, out var intrinsicValue);

			EFlyweightEffectiveSource source;
			T value;

			if (isSuppressed)
			{
				source = EFlyweightEffectiveSource.Suppressed;
				value = default;
			}
			else if (!recordSupplies)
			{
				source = hasLocal
					? EFlyweightEffectiveSource.LocalOnly
					: EFlyweightEffectiveSource.None;
				value = hasLocal ? world.Get<T>(context.NativeEntity) : default;
			}
			else
			{
				source = hasLocal
					? EFlyweightEffectiveSource.Deviation
					: EFlyweightEffectiveSource.Intrinsic;
				value = hasLocal ? world.Get<T>(context.NativeEntity) : intrinsicValue;
			}

			result = new FlyweightEffectiveResult<T>(
				source,
				value,
				EFlyweightBindingState.Valid,
				isSuppressed && hasLocal);

			return true;
		}

		/// <summary>
		/// Hot read of the effective value: a read-only reference to the local
		/// deviation (or an unbound/invalidly bound entity's local component,
		/// which follows ordinary local semantics) or to the shared intrinsic
		/// table entry. The reference is valid only within the documented
		/// execution phase in which it was obtained and must not escape
		/// structural mutation, record retirement, or table relocation; the
		/// backend does not guard misuse. Suppression wins over a coexisting
		/// local value: a suppressed component has no effective value to
		/// reference. Fails for dead entities and for entities whose effective
		/// value is absent — suppressed, unbound without a local component,
		/// invalidly bound without a local component, or not supplied by the
		/// bound record.
		/// </summary>
		public ref readonly T ReadEffectiveReadonly<T>(EntityRef entity)
		{
			var componentType = typeof(T);

			if (!registry.TryGetComponentId(componentType, out var componentId))
				throw new ArgumentException(
					$"Component type '{componentType}' is not registered as an intrinsic-capable component.",
					nameof(T));

			if (!TryGetBindingContext(entity, out var context))
				throw new InvalidOperationException(
					$"Entity {entity} does not resolve in this manager's world; no effective read is possible.");

			bool hasLocal = world.Has<T>(context.NativeEntity);

			if (context.State == EFlyweightBindingState.Valid)
			{
				registry.TryGetComponentOrdinal(componentType, out var ordinal);

				if (IsSuppressed(context.Binding, ordinal))
					throw new InvalidOperationException(
						$"Effective component '{componentType}' is suppressed; there is no effective value to read.");
			}

			if (hasLocal)
			{
				ref T local = ref world.Get<T>(context.NativeEntity);
				return ref local;
			}

			if (context.State == EFlyweightBindingState.Invalid)
				throw new InvalidOperationException(
					$"Entity {entity} carries a binding whose record does not resolve; no effective value exists.");

			if (context.State == EFlyweightBindingState.Unbound)
				throw new InvalidOperationException(
					$"Entity {entity} is not bound and carries no local '{componentType}'.");

			if (!registry.TryGetComponent<T>(context.Binding.Record, componentId, out _))
				throw new InvalidOperationException(
					$"Effective component '{componentType}' is absent; there is no effective value to read.");

			return ref registry.GetComponent<T>(context.Binding.Record, componentId);
		}

		#endregion

		#region Write operations

		/// <summary>
		/// Creates or replaces the entity's local value of an intrinsic-capable
		/// component and clears its suppression, at this structural boundary.
		/// The emitted effective change reflects the logical transition even
		/// when the physical operation was an Arch add: a first override of an
		/// inherited value is reported as a component change, never as a
		/// component add. An override equal to the intrinsic remains an override
		/// until explicit normalization. Fails for dead, unbound, or invalidly
		/// bound entities; a component type that is not intrinsic-capable is a
		/// programmer error.
		/// </summary>
		public bool SetEffective<T>(EntityRef entity, T value)
		{
			var componentType = typeof(T);

			if (!registry.TryGetComponentId(componentType, out var componentId))
				throw new ArgumentException(
					$"Component type '{componentType}' is not registered as an intrinsic-capable component.",
					nameof(T));

			if (!TryGetBindingContext(entity, out var context))
				return false;

			if (context.State != EFlyweightBindingState.Valid)
				return false;

			registry.TryGetComponentOrdinal(componentType, out var ordinal);

			bool hasLocal = world.Has<T>(context.NativeEntity);
			bool isSuppressed = IsSuppressed(context.Binding, ordinal);
			bool recordSupplies = registry.TryGetComponent<T>(context.Binding.Record, componentId, out var intrinsicValue);

			var beforeSource = ResolveSource(isSuppressed, hasLocal, recordSupplies);

			object beforeValue = null;

			if (hasLocal)
				beforeValue = world.Get<T>(context.NativeEntity);
			else if (recordSupplies)
				beforeValue = intrinsicValue;

			T newValue = value;

			if (hasLocal)
				world.Set<T>(context.NativeEntity, newValue);
			else
				world.Add<T>(context.NativeEntity, newValue);

			if (isSuppressed)
			{
				var updated = ClearSuppression(context.Binding, ordinal);
				world.Set<FlyweightBinding>(context.NativeEntity, updated);
			}

			var afterSource = recordSupplies
				? EFlyweightEffectiveSource.Deviation
				: EFlyweightEffectiveSource.LocalOnly;

			structuralEpoch++;
			EmitDerived(entity, componentType, beforeSource, beforeValue, afterSource, value);
			return true;
		}

		/// <summary>
		/// Resolves or creates isolated local storage for an intrinsic-capable
		/// component at this structural boundary and returns writable access to
		/// it — never to shared storage. A suppressed component's suppression is
		/// cleared and the inherited value is copied into the new local deviation
		/// (value-type components; strings, being immutable, copy their
		/// reference safely). An existing local value is returned as-is; clearing
		/// its suppression when suppressed is reported as the component becoming
		/// effective again. Reference-type intrinsic payloads are frozen shared
		/// instances the surface cannot isolate: obtaining writable access to
		/// one is rejected — supply an independent value through
		/// <see cref="SetEffective{T}"/> instead. Writing through the returned
		/// reference afterwards is not transparently detected; a system
		/// processing deviation values through local spans marks those values
		/// dirty explicitly.
		/// </summary>
		public ref T GetWritable<T>(EntityRef entity)
		{
			var componentType = typeof(T);

			if (!registry.TryGetComponentId(componentType, out var componentId))
				throw new ArgumentException(
					$"Component type '{componentType}' is not registered as an intrinsic-capable component.",
					nameof(T));

			if (!TryGetBindingContext(entity, out var context))
				throw new InvalidOperationException(
					$"Entity {entity} does not resolve in this manager's world; no effective write is possible.");

			if (context.State == EFlyweightBindingState.Unbound)
				throw new InvalidOperationException(
					$"Entity {entity} is not bound; effective writes require a valid binding.");

			if (context.State == EFlyweightBindingState.Invalid)
				throw new InvalidOperationException(
					$"Entity {entity} carries a binding whose record does not resolve.");

			registry.TryGetComponentOrdinal(componentType, out var ordinal);

			bool hasLocal = world.Has<T>(context.NativeEntity);
			bool isSuppressed = IsSuppressed(context.Binding, ordinal);

			if (hasLocal)
			{
				if (isSuppressed)
				{
					var updated = ClearSuppression(context.Binding, ordinal);
					world.Set<FlyweightBinding>(context.NativeEntity, updated);

					// The local value becomes effective again: absent -> present.
					structuralEpoch++;
					EmitRecord(entity, componentType, EEntityChangeKind.ComponentAdded);
				}

				ref T existing = ref world.Get<T>(context.NativeEntity);
				return ref existing;
			}

			bool recordSupplies = registry.TryGetComponent<T>(context.Binding.Record, componentId, out var intrinsicValue);

			if (!recordSupplies)
				throw new InvalidOperationException(
					$"The bound record does not supply '{componentType}'; there is no inherited value to materialize. Use ordinary component APIs for local-only components.");

			if (componentType.IsClass && componentType != typeof(string))
				throw new InvalidOperationException(
					$"Reference-type intrinsic payload '{componentType}' is a frozen shared instance; the surface cannot isolate a writable copy. Use SetEffective with an independent value instead.");

			T copy = intrinsicValue;
			world.Add<T>(context.NativeEntity, copy);

			if (isSuppressed)
			{
				var updated = ClearSuppression(context.Binding, ordinal);
				world.Set<FlyweightBinding>(context.NativeEntity, updated);
			}

			var beforeSource = isSuppressed
				? EFlyweightEffectiveSource.Suppressed
				: EFlyweightEffectiveSource.Intrinsic;

			structuralEpoch++;
			EmitDerived(entity, componentType, beforeSource, intrinsicValue, EFlyweightEffectiveSource.Deviation, copy);

			ref T materialized = ref world.Get<T>(context.NativeEntity);
			return ref materialized;
		}

		/// <summary>
		/// Removes the effective value of an intrinsic-capable component at this
		/// structural boundary. For an intrinsic-only or overridden value it
		/// removes the local value (when present) and leaves a suppression
		/// tombstone, reported as a component removal; the shared record is not
		/// deleted. For a component the record does not supply, the local value
		/// is removed without a tombstone (suppression of an absent type is
		/// normalized away). Removing an ordinary local-only component uses
		/// ordinary component removal and leaves no tombstone. Fails for dead,
		/// unbound, or invalidly bound entities; an absent-or-already-suppressed
		/// component is an idempotent success without records.
		/// </summary>
		public bool RemoveEffective<T>(EntityRef entity)
		{
			var componentType = typeof(T);

			if (!registry.TryGetComponentId(componentType, out var componentId))
				throw new ArgumentException(
					$"Component type '{componentType}' is not registered as an intrinsic-capable component.",
					nameof(T));

			if (!TryGetBindingContext(entity, out var context))
				return false;

			if (context.State != EFlyweightBindingState.Valid)
				return false;

			registry.TryGetComponentOrdinal(componentType, out var ordinal);

			bool hasLocal = world.Has<T>(context.NativeEntity);
			bool isSuppressed = IsSuppressed(context.Binding, ordinal);
			bool recordSupplies = registry.TryGetComponent<T>(context.Binding.Record, componentId, out var intrinsicValue);

			var beforeSource = ResolveSource(isSuppressed, hasLocal, recordSupplies);

			object beforeValue = null;

			if (hasLocal)
				beforeValue = world.Get<T>(context.NativeEntity);
			else if (recordSupplies)
				beforeValue = intrinsicValue;

			if (recordSupplies)
			{
				if (hasLocal || !isSuppressed)
					structuralEpoch++;

				if (hasLocal)
					world.Remove<T>(context.NativeEntity);

				if (!isSuppressed)
				{
					var updated = SetSuppression(context.Binding, ordinal);
					world.Set<FlyweightBinding>(context.NativeEntity, updated);

					// Intrinsic-only or overridden value -> tombstone: present -> absent.
					EmitDerived(entity, componentType, beforeSource, beforeValue, EFlyweightEffectiveSource.Suppressed, null);
				}

				// Already suppressed: the effective state is unchanged (the
				// inconsistent native case resolves its local value silently).
				return true;
			}

			if (hasLocal)
			{
				structuralEpoch++;
				world.Remove<T>(context.NativeEntity);

				// Local-only value: removed without a tombstone.
				EmitDerived(entity, componentType, beforeSource, beforeValue, EFlyweightEffectiveSource.None, null);
			}

			return true;
		}

		/// <summary>
		/// Removes the entity's local deviation and suppression of an
		/// intrinsic-capable component at this structural boundary, returning it
		/// to the pinned record's intrinsic value: reverting an override is
		/// reported as a component change, and reverting a suppression to an
		/// inherited value as a component add. When the record does not supply
		/// the component, the local-only value is removed (reported as a
		/// component removal) — reverting to the record's state, which is
		/// absence. Already-intrinsic components revert as an idempotent success
		/// without records. Fails for dead, unbound, or invalidly bound entities.
		/// </summary>
		public bool Revert<T>(EntityRef entity)
		{
			var componentType = typeof(T);

			if (!registry.TryGetComponentId(componentType, out var componentId))
				throw new ArgumentException(
					$"Component type '{componentType}' is not registered as an intrinsic-capable component.",
					nameof(T));

			if (!TryGetBindingContext(entity, out var context))
				return false;

			if (context.State != EFlyweightBindingState.Valid)
				return false;

			registry.TryGetComponentOrdinal(componentType, out var ordinal);

			bool hasLocal = world.Has<T>(context.NativeEntity);
			bool isSuppressed = IsSuppressed(context.Binding, ordinal);
			bool recordSupplies = registry.TryGetComponent<T>(context.Binding.Record, componentId, out var intrinsicValue);

			var beforeSource = ResolveSource(isSuppressed, hasLocal, recordSupplies);

			object beforeValue = null;

			if (hasLocal)
				beforeValue = world.Get<T>(context.NativeEntity);
			else if (recordSupplies)
				beforeValue = intrinsicValue;

			if (recordSupplies)
			{
				if (hasLocal || isSuppressed)
					structuralEpoch++;

				if (hasLocal)
					world.Remove<T>(context.NativeEntity);

				if (isSuppressed)
				{
					var updated = ClearSuppression(context.Binding, ordinal);
					world.Set<FlyweightBinding>(context.NativeEntity, updated);
				}

				EmitDerived(entity, componentType, beforeSource, beforeValue, EFlyweightEffectiveSource.Intrinsic, intrinsicValue);
				return true;
			}

			if (hasLocal)
			{
				structuralEpoch++;
				world.Remove<T>(context.NativeEntity);
				EmitDerived(entity, componentType, beforeSource, beforeValue, EFlyweightEffectiveSource.None, null);
			}

			return true;
		}

		/// <summary>
		/// Removes every intrinsic-capable local deviation and suppression of a
		/// validly bound entity at this structural boundary, returning those
		/// components to the pinned record's intrinsic values: reverted overrides
		/// are reported as component changes, reverted suppressions as component
		/// adds, and local-only values of components the record does not supply
		/// as component removals. The binding and ordinary local runtime
		/// components are preserved. Fails for dead, unbound, or invalidly bound
		/// entities.
		/// </summary>
		public bool RevertAllDeviations(EntityRef entity)
		{
			if (!TryGetBindingContext(entity, out var context))
				return false;

			if (context.State != EFlyweightBindingState.Valid)
				return false;

			var planned = new List<(Type ComponentType, EEntityChangeKind Kind)>();
			var handled = new HashSet<Type>();
			var anyMutation = false;

			foreach (var componentType in context.Descriptor.AllComponentTypes)
			{
				if (!registry.TryGetComponentId(componentType, out var componentId))
					continue;

				registry.TryGetComponentOrdinal(componentType, out var ordinal);

				bool isSuppressed = IsSuppressed(context.Binding, ordinal);
				bool recordSupplies = RecordSuppliesComponent(context.Binding.Record, componentId);

				var beforeSource = isSuppressed
					? EFlyweightEffectiveSource.Suppressed
					: recordSupplies
						? EFlyweightEffectiveSource.Deviation
						: EFlyweightEffectiveSource.LocalOnly;

				if (context.Descriptor.TryRemoveComponent(componentType))
					anyMutation = true;

				var afterSource = recordSupplies
					? EFlyweightEffectiveSource.Intrinsic
					: EFlyweightEffectiveSource.None;

				var kind = DeriveKind(beforeSource, null, afterSource, null);

				if (kind.HasValue)
				{
					handled.Add(componentType);
					planned.Add((componentType, kind.Value));
				}
			}

			if (registry.TryGetRecordComponentIds(context.Binding.Record, out var recordIds))
			{
				foreach (var componentId in recordIds)
				{
					if (!registry.TryGetComponentType(componentId, out var componentType))
						continue;

					if (handled.Contains(componentType))
						continue;

					registry.TryGetComponentOrdinal(componentType, out var ordinal);

					if (!IsSuppressed(context.Binding, ordinal))
						continue;

					// Suppressed without a local value: revert to the inherited value.
					planned.Add((componentType, EEntityChangeKind.ComponentAdded));
				}
			}

			if (HasAnySuppression(context.Binding))
			{
				var updated = new FlyweightBinding(context.Binding.Record, context.Binding.Version + 1, 0UL, null);
				world.Set<FlyweightBinding>(context.NativeEntity, updated);
				anyMutation = true;
			}

			if (anyMutation)
				structuralEpoch++;

			EmitPlanned(entity, planned);
			return true;
		}

		/// <summary>
		/// Removes the deviations of a validly bound entity that are exactly
		/// equal to the pinned record's intrinsic values at this structural
		/// boundary, returning those components to their intrinsic source
		/// (reported as component changes). Comparison uses default structural
		/// equality: value-type and string components compare by value;
		/// reference-type components normalize only when reference-identical to
		/// the frozen intrinsic instance. Local-only components (components the
		/// record does not supply) and the inconsistent native state are left
		/// untouched. Fails for dead, unbound, or invalidly bound entities.
		/// </summary>
		public bool NormalizeDeviations(EntityRef entity)
		{
			if (!TryGetBindingContext(entity, out var context))
				return false;

			if (context.State != EFlyweightBindingState.Valid)
				return false;

			var planned = new List<(Type ComponentType, EEntityChangeKind Kind)>();

			foreach (var componentType in context.Descriptor.AllComponentTypes)
			{
				if (!registry.TryGetComponentId(componentType, out var componentId))
					continue;

				if (!RecordSuppliesComponent(context.Binding.Record, componentId))
					continue;

				registry.TryGetComponentOrdinal(componentType, out var ordinal);

				if (IsSuppressed(context.Binding, ordinal))
					continue;

				if (!context.Descriptor.TryGetComponent(componentType, out var localValue))
					continue;

				var intrinsicValue = ReadRecordValueBoxed(componentType, componentId, context.Binding.Record);

				if (!Equals(localValue, intrinsicValue))
					continue;

				context.Descriptor.TryRemoveComponent(componentType);

				// Deviation equal to the intrinsic -> intrinsic: the source
				// transition is reported as a component change.
				planned.Add((componentType, EEntityChangeKind.ComponentChanged));
			}

			if (planned.Count > 0)
				structuralEpoch++;

			EmitPlanned(entity, planned);
			return true;
		}

		/// <summary>
		/// Inspects the entity's flyweight state: binding state, pinned record
		/// reference, binding version, resolved record revision, and one entry
		/// per inspected intrinsic-capable component (effective source, local
		/// presence, suppression, and the inconsistent native state). Fails for
		/// dead or foreign entities. Byte-level memory and network cost reporting
		/// is not part of this inspection.
		/// </summary>
		public bool TryInspect(EntityRef entity, out FlyweightInspectionResult result)
		{
			result = default;

			if (!TryGetBindingContext(entity, out var context))
				return false;

			var entries = new List<FlyweightInspectionEntry>();
			var covered = new HashSet<Type>();
			uint recordRevision = 0;

			if (context.State == EFlyweightBindingState.Valid)
			{
				registry.TryResolve(context.Binding.Record, out var info);
				recordRevision = info.Revision;

				if (registry.TryGetRecordComponentIds(context.Binding.Record, out var recordIds))
				{
					foreach (var componentId in recordIds)
					{
						if (!registry.TryGetComponentType(componentId, out var componentType))
							continue;

						covered.Add(componentType);
						entries.Add(InspectEntry(context, componentType));
					}
				}
			}

			foreach (var componentType in context.Descriptor.AllComponentTypes)
			{
				if (covered.Contains(componentType))
					continue;

				if (!registry.TryGetComponentId(componentType, out _))
					continue;

				covered.Add(componentType);
				entries.Add(InspectEntry(context, componentType));
			}

			result = new FlyweightInspectionResult(
				context.State,
				context.State == EFlyweightBindingState.Unbound
					? IntrinsicRef.None
					: context.Binding.Record,
				context.State == EFlyweightBindingState.Unbound ? 0u : context.Binding.Version,
				recordRevision,
				entries);

			return true;
		}

		#endregion

		#region Internals

		/// <summary>
		/// The surface's monotonic structural epoch: advanced whenever a
		/// tracked operation actually mutates flyweight-visible state (binding
		/// create/remove/rebind, deviation or suppression writes, materialize,
		/// prototype reset, and lease reconciliation that releases bindings)
		/// and at the snapshot restore's lease-rebuild point. It never
		/// decreases and a restore advances it without resetting it, so derived
		/// group and match caches tagged with an earlier epoch can never
		/// resolve after a rollback or restore — the monotonic rollback-safe
		/// cache epoch of the non-owning derived-cache invariant. Idempotent
		/// no-op calls do not advance it, so caches stay useful across repeated
		/// no-op boundary operations.
		/// </summary>
		internal ulong StructuralEpoch => structuralEpoch;

		private struct BindingContext
		{
			public ArchECSEntityDescriptor Descriptor;

			public Entity NativeEntity;

			public FlyweightBinding Binding;

			public EFlyweightBindingState State;
		}

		private bool TryGetBindingContext(EntityRef entity, out BindingContext context)
		{
			context = default;

			if (!manager.TryGetEntity(entity, out var descriptor))
				return false;

			if (!(descriptor is ArchECSEntityDescriptor ecs) || !ecs.IsAlive)
				return false;

			var native = ecs.Entity;

			if (!world.Has<FlyweightBinding>(native))
			{
				context = new BindingContext
				{
					Descriptor = ecs,
					NativeEntity = native,
					State = EFlyweightBindingState.Unbound
				};
				return true;
			}

			var binding = world.Get<FlyweightBinding>(native);

			var state = registry.TryResolve(binding.Record, out _)
				? EFlyweightBindingState.Valid
				: EFlyweightBindingState.Invalid;

			context = new BindingContext
			{
				Descriptor = ecs,
				NativeEntity = native,
				Binding = binding,
				State = state
			};
			return true;
		}

		private static EFlyweightEffectiveSource ResolveSource(
			bool isSuppressed,
			bool hasLocal,
			bool recordSupplies)
		{
			if (isSuppressed)
				return EFlyweightEffectiveSource.Suppressed;

			if (hasLocal)
				return recordSupplies
					? EFlyweightEffectiveSource.Deviation
					: EFlyweightEffectiveSource.LocalOnly;

			return recordSupplies
				? EFlyweightEffectiveSource.Intrinsic
				: EFlyweightEffectiveSource.None;
		}

		private static bool IsPresent(EFlyweightEffectiveSource source)
		{
			return source == EFlyweightEffectiveSource.Intrinsic
				|| source == EFlyweightEffectiveSource.Deviation
				|| source == EFlyweightEffectiveSource.LocalOnly;
		}

		private static EEntityChangeKind? DeriveKind(
			EFlyweightEffectiveSource before,
			object beforeValue,
			EFlyweightEffectiveSource after,
			object afterValue)
		{
			bool beforePresent = IsPresent(before);
			bool afterPresent = IsPresent(after);

			if (!beforePresent && !afterPresent)
				return null;

			if (!beforePresent)
				return EEntityChangeKind.ComponentAdded;

			if (!afterPresent)
				return EEntityChangeKind.ComponentRemoved;

			bool valueEqual = beforeValue == null
				? afterValue == null
				: beforeValue.Equals(afterValue);

			return before == after && valueEqual
				? null
				: EEntityChangeKind.ComponentChanged;
		}

		private void EmitRecord(EntityRef entity, Type componentType, EEntityChangeKind kind)
		{
			effectiveChangeRecorder?.Invoke(entity, componentType, kind);
		}

		private void EmitDerived(
			EntityRef entity,
			Type componentType,
			EFlyweightEffectiveSource before,
			object beforeValue,
			EFlyweightEffectiveSource after,
			object afterValue)
		{
			var kind = DeriveKind(before, beforeValue, after, afterValue);

			if (kind.HasValue)
				EmitRecord(entity, componentType, kind.Value);
		}

		private void EmitPlanned(EntityRef entity, List<(Type ComponentType, EEntityChangeKind Kind)> planned)
		{
			foreach (var plannedChange in planned)
				EmitRecord(entity, plannedChange.ComponentType, plannedChange.Kind);
		}

		private bool RecordSuppliesComponent(IntrinsicRef record, uint componentId)
		{
			if (!registry.TryGetRecordComponentIds(record, out var ids))
				return false;

			int low = 0;
			int high = ids.Count - 1;

			while (low <= high)
			{
				int mid = low + ((high - low) / 2);
				int comparison = ids[mid].CompareTo(componentId);

				if (comparison == 0)
					return true;

				if (comparison < 0)
					low = mid + 1;
				else
					high = mid - 1;
			}

			return false;
		}

		private static bool IsSuppressed(in FlyweightBinding binding, int ordinal)
		{
			if (ordinal < InlineSuppressionCapacity)
				return (binding.SuppressionMask & (1UL << ordinal)) != 0;

			var spill = binding.SuppressionSpill;

			if (spill == null)
				return false;

			return Array.BinarySearch(spill, ordinal) >= 0;
		}

		private static FlyweightBinding SetSuppression(in FlyweightBinding binding, int ordinal)
		{
			if (ordinal < InlineSuppressionCapacity)
			{
				return new FlyweightBinding(
					binding.Record,
					binding.Version + 1,
					binding.SuppressionMask | (1UL << ordinal),
					binding.SuppressionSpill);
			}

			return new FlyweightBinding(
				binding.Record,
				binding.Version + 1,
				binding.SuppressionMask,
				AddToSpill(binding.SuppressionSpill, ordinal));
		}

		private static FlyweightBinding ClearSuppression(in FlyweightBinding binding, int ordinal)
		{
			if (ordinal < InlineSuppressionCapacity)
			{
				return new FlyweightBinding(
					binding.Record,
					binding.Version + 1,
					binding.SuppressionMask & ~(1UL << ordinal),
					binding.SuppressionSpill);
			}

			return new FlyweightBinding(
				binding.Record,
				binding.Version + 1,
				binding.SuppressionMask,
				RemoveFromSpill(binding.SuppressionSpill, ordinal));
		}

		private static bool HasAnySuppression(in FlyweightBinding binding)
		{
			return binding.SuppressionMask != 0UL
				|| (binding.SuppressionSpill != null && binding.SuppressionSpill.Length > 0);
		}

		private static int[] AddToSpill(int[] spill, int ordinal)
		{
			if (spill == null)
				return new[] { ordinal };

			int index = Array.BinarySearch(spill, ordinal);

			if (index >= 0)
				return spill;

			int insertionPoint = ~index;
			var result = new int[spill.Length + 1];

			Array.Copy(spill, 0, result, 0, insertionPoint);
			result[insertionPoint] = ordinal;
			Array.Copy(spill, insertionPoint, result, insertionPoint + 1, spill.Length - insertionPoint);

			return result;
		}

		private static int[] RemoveFromSpill(int[] spill, int ordinal)
		{
			if (spill == null)
				return null;

			int index = Array.BinarySearch(spill, ordinal);

			if (index < 0)
				return spill;

			if (spill.Length == 1)
				return null;

			var result = new int[spill.Length - 1];

			Array.Copy(spill, 0, result, 0, index);
			Array.Copy(spill, index + 1, result, index, spill.Length - index - 1);

			return result;
		}

		private object ReadRecordValueBoxed(Type componentType, uint componentId, IntrinsicRef record)
		{
			// Type-driven reads of record values serve structural-boundary
			// operations only (materialize, rebind diff, normalization); the
			// generic read APIs remain the unboxed hot path.
			var method = typeof(IIntrinsicRegistry).GetMethod(nameof(IIntrinsicRegistry.TryGetComponent));
			var generic = method.MakeGenericMethod(componentType);
			var arguments = new object[] { record, componentId, null };
			var resolved = (bool)generic.Invoke(registry, arguments);
			return resolved ? arguments[2] : null;
		}

		private void ClearRegisteredLocals(in BindingContext context)
		{
			foreach (var componentType in context.Descriptor.AllComponentTypes)
			{
				if (registry.TryGetComponentId(componentType, out _))
					context.Descriptor.TryRemoveComponent(componentType);
			}
		}

		private void CollectResetDiff(
			EntityRef entity,
			in BindingContext context,
			in FlyweightBinding beforeBinding,
			in FlyweightSpawnRecipe recipe,
			Type componentType,
			List<(Type ComponentType, EEntityChangeKind Kind)> planned)
		{
			if (!registry.TryGetComponentId(componentType, out var componentId))
				return;

			registry.TryGetComponentOrdinal(componentType, out var ordinal);

			bool hasLocal = context.Descriptor.TryGetComponent(componentType, out var localValue);
			bool isSuppressed = IsSuppressed(beforeBinding, ordinal);
			bool oldSupplies = RecordSuppliesComponent(beforeBinding.Record, componentId);

			var beforeSource = ResolveSource(isSuppressed, hasLocal, oldSupplies);

			object beforeValue = null;

			if (beforeSource == EFlyweightEffectiveSource.Intrinsic)
				beforeValue = ReadRecordValueBoxed(componentType, componentId, beforeBinding.Record);
			else if (hasLocal)
				beforeValue = localValue;

			bool recipeSupplies = RecordSuppliesComponent(recipe.Record, componentId);
			bool recipeLocal = false;
			object recipeValue = null;

			if (recipe.Components != null)
			{
				foreach (var component in recipe.Components)
				{
					if (component.Key != componentType)
						continue;

					recipeLocal = true;
					recipeValue = component.Value;
					break;
				}
			}

			bool recipeSuppressed = false;

			if (recipe.InitiallySuppressed != null)
			{
				foreach (var suppressedType in recipe.InitiallySuppressed)
				{
					if (suppressedType == componentType)
					{
						recipeSuppressed = true;
						break;
					}
				}
			}

			EFlyweightEffectiveSource afterSource;
			object afterValue;

			if (recipeSuppressed)
			{
				afterSource = EFlyweightEffectiveSource.Suppressed;
				afterValue = null;
			}
			else if (recipeLocal)
			{
				afterSource = recipeSupplies
					? EFlyweightEffectiveSource.Deviation
					: EFlyweightEffectiveSource.LocalOnly;
				afterValue = recipeValue;
			}
			else if (recipeSupplies)
			{
				afterSource = EFlyweightEffectiveSource.Intrinsic;
				afterValue = ReadRecordValueBoxed(componentType, componentId, recipe.Record);
			}
			else
			{
				afterSource = EFlyweightEffectiveSource.None;
				afterValue = null;
			}

			var kind = DeriveKind(beforeSource, beforeValue, afterSource, afterValue);

			if (kind.HasValue)
				planned.Add((componentType, kind.Value));
		}

		private bool ValidateRecipe(FlyweightSpawnRecipe recipe)
		{
			if (!registry.TryResolve(recipe.Record, out var info))
				return false;

			if (info.OwningDomain != owningDomain)
				return false;

			if (recipe.Components != null)
			{
				var seen = new HashSet<Type>();

				foreach (var component in recipe.Components)
				{
					if (component.Key == null || !seen.Add(component.Key))
						return false;
				}
			}

			if (recipe.InitiallySuppressed != null)
			{
				if (!registry.TryGetRecordComponentIds(recipe.Record, out var recordIds))
					return false;

				foreach (var componentType in recipe.InitiallySuppressed)
				{
					if (!registry.TryGetComponentId(componentType, out var componentId))
						return false;

					bool supplied = false;

					foreach (var recordId in recordIds)
					{
						if (recordId == componentId)
						{
							supplied = true;
							break;
						}
					}

					if (!supplied)
						return false;
				}
			}

			return true;
		}

		private void ReleaseTrackedBinding(EntityRef entity)
		{
			if (!bindings.TryGetValue(entity, out var lease))
				return;

			registry.ReleaseLease(lease);
			bindings.Remove(entity);
		}

		private FlyweightInspectionEntry InspectEntry(in BindingContext context, Type componentType)
		{
			registry.TryGetComponentOrdinal(componentType, out var ordinal);
			registry.TryGetComponentId(componentType, out var componentId);

			bool hasLocal = context.Descriptor.TryGetComponent(componentType, out _);
			bool isSuppressed = context.State != EFlyweightBindingState.Unbound
				&& IsSuppressed(context.Binding, ordinal);
			bool recordSupplies = context.State == EFlyweightBindingState.Valid
				&& RecordSuppliesComponent(context.Binding.Record, componentId);

			// The inspection reports the same resolution as the effective read:
			// an unbound or invalidly bound entity's existing local value is a
			// local-only component, never silently dropped.
			var source = context.State == EFlyweightBindingState.Valid
				? ResolveSource(isSuppressed, hasLocal, recordSupplies)
				: hasLocal
					? EFlyweightEffectiveSource.LocalOnly
					: EFlyweightEffectiveSource.None;

			return new FlyweightInspectionEntry(
				componentType,
				source,
				hasLocal,
				isSuppressed,
				isSuppressed && hasLocal);
		}

		#endregion
	}
}