using HereticalSolutions.Entities.Hierarchy;

namespace HereticalSolutions.Entities.Transform
{
	/// <summary>
	/// Per-frame world-transform resolution: composes each entity's local
	/// matrix with its ancestors' world matrices over an
	/// <see cref="IEcsHierarchy"/> and an <see cref="ILocalTransformProvider"/>,
	/// so world positions are available to simulations and render alike — not
	/// just to a render-specific resolve. Each pass memoizes one composition
	/// per entity (no repeated ancestor walks), and snapshots are versioned so
	/// unchanged entities keep their version across passes.
	/// </summary>
	public interface IEcsWorldTransformResolver
	{
		/// <summary>
		/// Recomputes the world transform of every entity reported by the local
		/// provider, composing local matrices down each parent chain. Ancestors
		/// touched by the composition also receive snapshots (an ancestor
		/// without a local transform contributes its composed chain). Entities
		/// outside the current provider set keep their last resolved snapshot.
		/// </summary>
		void ResolveAll();

		/// <summary>
		/// Outputs the entity's latest resolved snapshot; false before the
		/// entity has been resolved or after it was removed.
		/// </summary>
		bool TryGetWorldTransform(EntityRef entity, out WorldTransformSnapshot snapshot);

		/// <summary>
		/// Drops the entity's snapshot, version, and cached resolution so the
		/// resolver does not retain state for despawned entities. False only
		/// for an invalid reference; idempotent — removing an entity that was
		/// never resolved succeeds without doing anything. Resolver state is
		/// derived from the provider: an entity the provider still reports is
		/// resolved again on the next <see cref="ResolveAll"/> pass.
		/// </summary>
		bool TryRemoveEntity(EntityRef entity);
	}
}