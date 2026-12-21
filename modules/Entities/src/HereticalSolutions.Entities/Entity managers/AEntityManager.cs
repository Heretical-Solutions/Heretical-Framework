using System;
using System.Collections.Generic;

namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Core entity manager: ref allocation with generation counters (ABA-safe),
	/// descriptor registry, staged spawn pipeline with transactional rollback,
	/// teardown protocol, disposal. Backends derive from this and implement only
	/// the native-entity hooks — no copy-pasted registry boilerplate per backend.
	/// Reference-based queries are world-qualified — a reference resolves here
	/// only when it names this manager's world or the world-agnostic -1 sentinel
	/// — and truthful about liveness: an entity whose native entity was destroyed
	/// directly through the backend is not live, while its registration record
	/// survives until reconciled by <see cref="TryDespawn"/> or by a
	/// pre-allocated spawn claiming the slot.
	/// </summary>
	public abstract class AEntityManager : IEntityManagerWithPrototypes
	{
		private const int WorldAgnosticWorldId = -1;

		#region Registry and ref allocation

		private readonly Dictionary<long, IEntityDescriptor> registry =
			new Dictionary<long, IEntityDescriptor>();

		private readonly Dictionary<long, int> generations =
			new Dictionary<long, int>();

		private readonly Stack<long> freeSlots = new Stack<long>();

		private long nextId;

		private readonly Dictionary<long, SpawnRequest> stasisRequests =
			new Dictionary<long, SpawnRequest>();

		private bool disposed;

		#endregion

		#region Pipeline configuration

		private readonly List<KeyValuePair<ESpawnStage, ISpawnStage>> customStages =
			new List<KeyValuePair<ESpawnStage, ISpawnStage>>();

		private readonly List<IPostSpawnHandler> postSpawnHandlers =
			new List<IPostSpawnHandler>();

		private IPrototypeRepository prototypeRepository;

		#endregion

		protected AEntityManager(int worldId)
		{
			WorldId = worldId;
		}

		public int WorldId { get; }

		/// <summary>Optional view binder. Null = no view stages.</summary>
		public IViewBinder ViewBinder { get; set; }

		public IPrototypeRepository Prototypes
		{
			get => prototypeRepository ??= new PrototypeRepository();
			set => prototypeRepository = value;
		}

		public IReadOnlyList<IPostSpawnHandler> PostSpawnHandlers => postSpawnHandlers;

		/// <summary>
		/// Insert a custom stage executed after the given built-in stage.
		/// </summary>
		public void AddSpawnStage(ESpawnStage after, ISpawnStage stage)
		{
			customStages.Add(new KeyValuePair<ESpawnStage, ISpawnStage>(after, stage));
		}

		public void AddPostSpawnHandler(IPostSpawnHandler handler)
		{
			postSpawnHandlers.Add(handler);
		}

		#region Backend hooks (the only per-backend surface)

		/// <summary>Create the native entity (Arch Entity, GameObject, ...).</summary>
		protected abstract bool TryCreateNativeEntity(
			SpawnContext context,
			out object nativeEntity,
			out string reason);

		/// <summary>Destroy the native entity. Must tolerate partially initialized entities.</summary>
		protected abstract void DestroyNativeEntity(object nativeEntity);

		/// <summary>Backend-truth liveness query backing descriptor.IsAlive.</summary>
		protected abstract bool QueryIsAlive(object nativeEntity);

		/// <summary>Internal bridge so descriptors can query liveness.</summary>
		internal bool IsAliveNative(object nativeEntity) => QueryIsAlive(nativeEntity);

		/// <summary>Create the (possibly pooled) descriptor for a spawn.</summary>
		protected abstract AEntityDescriptor CreateDescriptor(SpawnContext context);

		/// <summary>
		/// Apply the prototype's compiled component plan. Base: fail if a prototype
		/// is requested but the backend has no prototype support wired.
		/// </summary>
		protected virtual bool TryApplyPrototype(SpawnContext context, out string reason)
		{
			if (context.Request.Prototype == null)
			{
				reason = null;
				return true;
			}

			reason = "Prototype application is not supported by this backend";
			return false;
		}

		/// <summary>
		/// Clone source components onto the new entity (CLONE). Base: unsupported.
		/// </summary>
		protected virtual bool TryApplyCloneSource(SpawnContext context, out string reason)
		{
			reason = "Clone spawning is not supported by this backend";
			return false;
		}

		/// <summary>
		/// Apply per-spawn component overrides. Base: route through the
		/// descriptor's component interface (add or replace per component).
		/// </summary>
		protected virtual bool TryApplyOverrides(SpawnContext context, out string reason)
		{
			var overrides = context.Request.Overrides;

			if (overrides == null || overrides.Count == 0)
			{
				reason = null;
				return true;
			}

			if (!(context.Descriptor is IEntityWithComponents components))
			{
				reason = "Descriptor does not support components";
				return false;
			}

			foreach (var componentOverride in overrides)
			{
				bool ok = components.HasComponent(componentOverride.ComponentType)
					? components.TryReplaceComponent(
						componentOverride.ComponentType,
						componentOverride.ComponentValue)
					: components.TryAddComponent(
						componentOverride.ComponentType,
						componentOverride.ComponentValue);

				if (!ok)
				{
					reason = $"Failed to apply override for component {componentOverride.ComponentType?.Name}";
					return false;
				}
			}

			context.Descriptor.RecordAppliedOverrides(overrides);

			reason = null;
			return true;
		}

		/// <summary>Seed transform stage. Base: no-op unless a backend opts in.</summary>
		protected virtual bool TrySeedTransform(SpawnContext context, out string reason)
		{
			reason = null;
			return true;
		}

		#endregion

		#region IReadOnlyEntityManager

		public bool HasEntity(EntityRef entityRef)
		{
			return ResolveLiveEntity(entityRef, out _);
		}

		public bool TryGetEntity(EntityRef entityRef, out IEntityDescriptor descriptor)
		{
			return ResolveLiveEntity(entityRef, out descriptor);
		}

		public bool IsRegistered(EntityRef entityRef)
		{
			return entityRef.IsValid
				&& MatchesWorld(entityRef)
				&& ValidateGeneration(entityRef)
				&& registry.ContainsKey(entityRef.Id);
		}

		/// <summary>
		/// World qualification: a reference resolves in this manager only when
		/// it names this manager's world or the world-agnostic sentinel (-1, no
		/// world constraint — resolution is purely local). Any other world id
		/// is foreign and never resolves here.
		/// </summary>
		private bool MatchesWorld(EntityRef entityRef)
		{
			return entityRef.WorldId == WorldId
				|| entityRef.WorldId == WorldAgnosticWorldId;
		}

		private bool ResolveLiveEntity(EntityRef entityRef, out IEntityDescriptor descriptor)
		{
			descriptor = null;

			if (!entityRef.IsValid || !MatchesWorld(entityRef) || !ValidateGeneration(entityRef))
				return false;

			if (!registry.TryGetValue(entityRef.Id, out var found) || !found.IsAlive)
				return false;

			descriptor = found;
			return true;
		}

		/// <summary>
		/// Generation-agnostic lookup by slot id (current generation). Prefer
		/// generation-validated EntityRef lookups in new code.
		/// </summary>
		public bool TryGetEntityById(long id, out IEntityDescriptor descriptor)
		{
			return registry.TryGetValue(id, out descriptor);
		}

		/// <summary>
		/// Enumerates the manager's registration records: one reference per
		/// registered slot (current generation, this manager's world). A
		/// registration whose native entity was destroyed directly through the
		/// backend is still enumerated until reconciled; filter with
		/// <see cref="HasEntity"/> or <c>descriptor.IsAlive</c> for liveness.
		/// </summary>
		public IEnumerable<EntityRef> AllRefs
		{
			get
			{
				foreach (var kvp in registry)
				{
					if (generations.TryGetValue(kvp.Key, out int generation))
						yield return new EntityRef(kvp.Key, generation, WorldId);
				}
			}
		}

		/// <summary>
		/// Enumerates the registered descriptors, including registrations whose
		/// native entity was destroyed directly through the backend until
		/// reconciled; filter with <see cref="HasEntity"/> or
		/// <c>descriptor.IsAlive</c> for liveness.
		/// </summary>
		public IEnumerable<IEntityDescriptor> AllEntities => registry.Values;

		#endregion

		#region IEntityManager

		public EntityRef Spawn(SpawnRequest request)
		{
			if (!TrySpawn(request, out var descriptor, out var error))
				throw new InvalidOperationException($"Spawn failed. {error}");

			return descriptor.Ref;
		}

		public bool TrySpawn(
			SpawnRequest request,
			out IEntityDescriptor descriptor,
			out SpawnError error)
		{
			descriptor = null;

			if (disposed)
			{
				error = new SpawnError(ESpawnStage.VALIDATION, "Manager is disposed");
				return false;
			}

			var context = RentContext(request);

			if (!RunPipeline(context, out error))
			{
				Rollback(context);
				ReturnContext(context);
				return false;
			}

			descriptor = context.Descriptor;

			// Retain the request for stasis respawn. The caller must
			// not return this request to a pool if it relies on stasis respawn.
			if (descriptor is IReusableEntity)
				stasisRequests[context.AllocatedRef.Id] = request;

			ReturnContext(context);
			return true;
		}

		public bool TryDespawn(EntityRef entityRef)
		{
			return TryDespawnInternal(entityRef, toStasis: false);
		}

		/// <summary>
		/// Despawn to stasis: the descriptor keeps its ref/generation
		/// and the spawn request is retained so TryRespawn can re-run the pipeline
		/// without the caller rebuilding it. The native entity is destroyed and
		/// the view released as usual.
		/// </summary>
		public bool TryDespawnToStasis(EntityRef entityRef)
		{
			return TryDespawnInternal(entityRef, toStasis: true);
		}

		/// <summary>
		/// Re-run the stored spawn request for a stasis descriptor. The
		/// reference must be valid, world-qualified (this manager's world or the
		/// world-agnostic -1 sentinel), and generation-current; a stale,
		/// foreign, or non-stasis reference fails without touching stasis state.
		/// </summary>
		public bool TryRespawn(
			EntityRef entityRef,
			out IEntityDescriptor descriptor,
			out SpawnError error)
		{
			descriptor = null;

			if (!entityRef.IsValid || !MatchesWorld(entityRef) || !ValidateGeneration(entityRef))
			{
				error = new SpawnError(
					ESpawnStage.VALIDATION,
					"Respawn reference is invalid, foreign, or stale");
				return false;
			}

			if (!stasisRequests.TryGetValue(entityRef.Id, out var request))
			{
				error = new SpawnError(ESpawnStage.VALIDATION, "Entity is not in stasis");
				return false;
			}

			// Re-spawn under the stasis identity (same slot + generation).
			request.WithPreAllocatedRef(entityRef);

			if (!TrySpawn(request, out descriptor, out error))
				return false;

			stasisRequests.Remove(entityRef.Id);
			return true;
		}

		#endregion

		#region Pipeline

		private bool RunPipeline(SpawnContext context, out SpawnError error)
		{
			// VALIDATION
			if (!Validate(context.Request, out string reason))
				return Fail(ESpawnStage.VALIDATION, reason, out error);

			// REF_ALLOCATION
			if (!TryAllocateRef(context, out reason))
				return Fail(ESpawnStage.REF_ALLOCATION, reason, out error);

			context.Cleanup.Push(() => RecycleRef(context.AllocatedRef));

			if (!RunCustomStages(ESpawnStage.REF_ALLOCATION, context, out error))
				return false;

			// NATIVE_CREATION
			if (!TryCreateNativeEntity(context, out var native, out reason))
				return Fail(ESpawnStage.NATIVE_CREATION, reason, out error);

			context.NativeEntity = native;
			// Closure reads context.NativeEntity at execution time so clone stages
			// that swap the native entity roll back the RIGHT object.
			context.Cleanup.Push(() => DestroyNativeEntity(context.NativeEntity));

			if (!RunCustomStages(ESpawnStage.NATIVE_CREATION, context, out error))
				return false;

			// DESCRIPTOR (not a pipeline stage; needed by downstream stages)
			context.Descriptor = CreateDescriptor(context);
			context.Descriptor.Initialize(
				context.AllocatedRef,
				context.Request.Prototype != null,
				context.Request.Prototype ?? PrototypeRef.None,
				context.Request.Ownership);

			// PROTOTYPE_APPLICATION
			if (!TryApplyPrototype(context, out reason))
				return Fail(ESpawnStage.PROTOTYPE_APPLICATION, reason, out error);

			if (!RunCustomStages(ESpawnStage.PROTOTYPE_APPLICATION, context, out error))
				return false;

			// CLONE (folded into prototype stage id: clone applies source components)
			if (context.Request.CloneSource != null
				&& !TryApplyCloneSource(context, out reason))
				return Fail(ESpawnStage.PROTOTYPE_APPLICATION, reason, out error);

			// OVERRIDE_APPLICATION
			if (!TryApplyOverrides(context, out reason))
				return Fail(ESpawnStage.OVERRIDE_APPLICATION, reason, out error);

			if (!RunCustomStages(ESpawnStage.OVERRIDE_APPLICATION, context, out error))
				return false;

			// TRANSFORM_SEEDING
			if (context.Request.Transform != null
				&& !TrySeedTransform(context, out reason))
				return Fail(ESpawnStage.TRANSFORM_SEEDING, reason, out error);

			// VIEW_BINDING
			if (context.Request.ViewBinding != null
				&& ViewBinder != null
				&& !ViewBinder.TryBindView(context, out reason))
				return Fail(ESpawnStage.VIEW_BINDING, reason, out error);

			// POST_SPAWN
			foreach (var handler in postSpawnHandlers)
				handler.OnPostSpawn(context);

			if (!RunCustomStages(ESpawnStage.POST_SPAWN, context, out error))
				return false;

			// REGISTRATION
			registry[context.AllocatedRef.Id] = context.Descriptor;

			error = SpawnError.None;
			return true;
		}

		private bool Validate(SpawnRequest request, out string reason)
		{
			if (request == null)
			{
				reason = "Request is null";
				return false;
			}

			if (request.PreAllocatedRef != null)
			{
				var r = request.PreAllocatedRef.Value;

				if (!r.IsValid)
				{
					reason = "Pre-allocated ref is invalid";
					return false;
				}

				if (!MatchesWorld(r))
				{
					reason = $"Pre-allocated ref world {r.WorldId} does not match this manager's world {WorldId}";
					return false;
				}

				// A live registration makes the slot unavailable. A registered
				// but natively destroyed entity is not in use by a live entity:
				// the pre-allocated claim takes the slot over and reconciles the
				// stale registration during allocation.
				if (registry.TryGetValue(r.Id, out var existing) && existing.IsAlive)
				{
					reason = $"Pre-allocated ref id {r.Id} is already in use";
					return false;
				}
			}

			if (request.CloneSource != null && !HasEntity(request.CloneSource.Value))
			{
				reason = "Clone source does not reference a live entity";
				return false;
			}

			reason = null;
			return true;
		}

		private bool RunCustomStages(
			ESpawnStage after,
			SpawnContext context,
			out SpawnError error)
		{
			foreach (var pair in customStages)
			{
				if (pair.Key != after)
					continue;

				if (!pair.Value.TryExecute(context, out string reason))
					return Fail(pair.Value.StageId, reason, out error);
			}

			error = SpawnError.None;
			return true;
		}

		private static bool Fail(ESpawnStage stage, string reason, out SpawnError error)
		{
			error = new SpawnError(stage, reason);
			return false;
		}

		private void Rollback(SpawnContext context)
		{
			while (context.Cleanup.Count > 0)
			{
				try
				{
					context.Cleanup.Pop()?.Invoke();
				}
				catch (Exception)
				{
					// Rollback must be best-effort and never mask the original
					// failure. Logging hook: backends may override OnRollbackError.
					OnRollbackError(context);
				}
			}
		}

		/// <summary>Called when a rollback undo action throws. Base: swallow.</summary>
		protected virtual void OnRollbackError(SpawnContext context)
		{
		}

		#endregion

		#region Ref allocation

		private bool TryAllocateRef(SpawnContext context, out string reason)
		{
			var preAllocated = context.Request.PreAllocatedRef;

			if (preAllocated != null)
			{
				// Reconcile a natively destroyed registration: a dead
				// registration is not an in-use slot, so the pre-allocated
				// claim takes the slot over and clears the stale record.
				if (registry.TryGetValue(preAllocated.Value.Id, out var staleRegistration)
					&& !staleRegistration.IsAlive)
				{
					registry.Remove(preAllocated.Value.Id);
					stasisRequests.Remove(preAllocated.Value.Id);
				}

				generations[preAllocated.Value.Id] = preAllocated.Value.Generation;

				if (preAllocated.Value.Id >= nextId)
					nextId = preAllocated.Value.Id + 1;

				context.AllocatedRef = new EntityRef(
					preAllocated.Value.Id,
					preAllocated.Value.Generation,
					WorldId);

				reason = null;
				return true;
			}

			long slot = freeSlots.Count > 0
				? freeSlots.Pop()
				: nextId++;

			int generation = generations.TryGetValue(slot, out int g) ? g : 0;
			generations[slot] = generation;

			context.AllocatedRef = new EntityRef(slot, generation, WorldId);

			reason = null;
			return true;
		}

		private void RecycleRef(EntityRef entityRef)
		{
			registry.Remove(entityRef.Id);
			stasisRequests.Remove(entityRef.Id);
			freeSlots.Push(entityRef.Id);
		}

		private bool ValidateGeneration(EntityRef entityRef)
		{
			return generations.TryGetValue(entityRef.Id, out int generation)
				&& generation == entityRef.Generation;
		}

		#endregion

		#region Despawn / teardown

		private bool TryDespawnInternal(EntityRef entityRef, bool toStasis)
		{
			// Registration-based resolution, not liveness: a registration whose
			// native entity was destroyed directly through the backend is
			// reconciled here — the registration is removed, the slot recycles,
			// and native destruction is best-effort (backends tolerate an
			// already-dead native entity).
			if (!entityRef.IsValid || !MatchesWorld(entityRef) || !ValidateGeneration(entityRef))
				return false;

			if (!registry.TryGetValue(entityRef.Id, out var descriptor))
				return false;

			ViewBinder?.ReleaseView(descriptor);

			var native = descriptor.EntityObject;

			if (native != null)
				DestroyNativeEntity(native);

			if (toStasis && descriptor is IReusableEntity reusable)
			{
				reusable.IsInStasis = true;
				registry.Remove(entityRef.Id);
				return true;
			}

			// Generation bump happens HERE (not in RecycleRef) so a stale ref
			// fails resolution even before the slot is reused.
			generations[entityRef.Id] = entityRef.Generation + 1;

			RecycleRef(entityRef);

			return true;
		}

		#endregion

		#region Context pooling
		private readonly Stack<SpawnContext> contextPool = new Stack<SpawnContext>();

		private SpawnContext RentContext(SpawnRequest request)
		{
			var context = contextPool.Count > 0
				? contextPool.Pop()
				: new SpawnContext();

			context.Manager = this;
			context.Request = request;

			return context;
		}

		private void ReturnContext(SpawnContext context)
		{
			context.Reset();
			contextPool.Push(context);
		}

		#endregion

		#region IDisposable

		public void Dispose()
		{
			if (disposed)
				return;

			disposed = true;

			foreach (var descriptor in registry.Values)
			{
				ViewBinder?.ReleaseView(descriptor);

				var native = descriptor.EntityObject;

				if (native != null)
					DestroyNativeEntity(native);
			}

			registry.Clear();
			generations.Clear();
			freeSlots.Clear();
			stasisRequests.Clear();

			OnDisposed();
		}

		protected virtual void OnDisposed()
		{
		}

		#endregion
	}
}
