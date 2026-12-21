using System;
using System.Collections.Generic;

namespace HereticalSolutions.Entities
{
	public interface IReadOnlyEntityManager
	{
		/// <summary>This manager's world id (matches EntityRef.WorldId of its entities).</summary>
		int WorldId { get; }

		/// <summary>
		/// True when the reference resolves to a live entity in this manager:
		/// the reference is valid, world-qualified (it names this manager's
		/// world or the world-agnostic -1 sentinel), generation-current,
		/// registered, and the backend reports the native entity alive. An
		/// entity whose native entity was destroyed directly through the
		/// backend is not live: its registration record survives until
		/// reconciled, but this query already reports false.
		/// </summary>
		bool HasEntity(EntityRef entityRef);

		/// <summary>
		/// Resolves a live entity under the same reference contract as
		/// <see cref="HasEntity"/> and outputs its descriptor on success.
		/// </summary>
		bool TryGetEntity(EntityRef entityRef, out IEntityDescriptor descriptor);

		/// <summary>
		/// True when this manager holds a registration record for the exact
		/// reference (valid, world-qualified, generation-current), regardless
		/// of native liveness. A registration can outlive native liveness when
		/// the native entity was destroyed directly through the backend;
		/// reconcile such a registration with
		/// <see cref="IEntityManager.TryDespawn"/>.
		/// </summary>
		bool IsRegistered(EntityRef entityRef);

		/// <summary>
		/// Generation-agnostic lookup by slot id (current generation). Prefer
		/// generation-validated EntityRef lookups in new code.
		/// </summary>
		bool TryGetEntityById(long id, out IEntityDescriptor descriptor);

		/// <summary>
		/// One reference per registration record (current generation, this
		/// manager's world). Enumerates registrations, not liveness: a
		/// reference whose native entity was destroyed directly through the
		/// backend is still enumerated until reconciled.
		/// </summary>
		IEnumerable<EntityRef> AllRefs { get; }

		/// <summary>
		/// One descriptor per registration record, including registrations
		/// whose native entity was destroyed directly through the backend
		/// until reconciled; filter with <see cref="HasEntity"/> or
		/// <see cref="IEntityDescriptor.IsAlive"/> for liveness.
		/// </summary>
		IEnumerable<IEntityDescriptor> AllEntities { get; }
	}

	public interface IEntityManager : IReadOnlyEntityManager, IDisposable
	{
		/// <summary>
		/// Spawn via the staged pipeline. Throws InvalidOperationException with the
		/// failing stage on failure — for programmer-error call sites.
		/// </summary>
		EntityRef Spawn(SpawnRequest request);

		/// <summary>
		/// Spawn via the staged pipeline with structured failure reporting.
		/// On failure the pipeline rolls back (native entity destroyed, view
		/// released, ref recycled) and error names the failed stage.
		/// </summary>
		bool TrySpawn(
			SpawnRequest request,
			out IEntityDescriptor descriptor,
			out SpawnError error);

		/// <summary>
		/// Despawn: runs the teardown protocol (view release/pool push, locator
		/// release) then destroys the native entity and recycles the ref
		/// (generation incremented). Also reconciles a registration whose
		/// native entity was destroyed directly through the backend: native
		/// destruction is best-effort (a backend that already reports the
		/// entity dead is not an error), the registration is removed, and the
		/// slot recycles.
		/// </summary>
		bool TryDespawn(EntityRef entityRef);
	}

	public interface IEntityManagerWithPrototypes : IEntityManager
	{
		IPrototypeRepository Prototypes { get; }
	}
}
