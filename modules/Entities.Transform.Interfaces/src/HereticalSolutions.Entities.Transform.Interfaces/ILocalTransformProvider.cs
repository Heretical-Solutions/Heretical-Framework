using System.Collections.Generic;

namespace HereticalSolutions.Entities.Transform
{
	/// <summary>
	/// Source of local transforms for world-transform resolution. The
	/// implementation decides where transforms live (an ECS component store, a
	/// simulation-owned table, ...) and which entities currently carry one;
	/// the resolver never queries a backend directly, so the same resolution
	/// service works over any storage.
	/// </summary>
	public interface ILocalTransformProvider
	{
		/// <summary>
		/// Outputs the entity's local transform; false when the entity carries
		/// none (an absent local transform resolves as identity during
		/// world-transform composition).
		/// </summary>
		bool TryGetLocalTransform(EntityRef entity, out LocalTransform transform);

		/// <summary>
		/// One reference per entity that currently carries a local transform,
		/// enumerated once per resolution pass.
		/// </summary>
		IEnumerable<EntityRef> GetTransformEntities();
	}
}