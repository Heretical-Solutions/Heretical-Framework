using System;

using System.Collections.Generic;

using Arch.Core;

namespace HereticalSolutions.Entities.Transform.ArchECS
{
	/// <summary>
	/// Arch-backed local-transform source: reads <see cref="LocalTransformComponent"/>
	/// from the world and maps canonical references to native entities through
	/// the entity manager's registration (live, generation-current,
	/// world-qualified — a reference that does not resolve in the manager
	/// carries no transform). Enumeration walks the manager's registrations and
	/// keeps the references whose native entity currently carries the
	/// component; references whose native entity was destroyed directly through
	/// the backend drop out once the manager reconciles them. The world must be
	/// the world the manager spawns into.
	/// </summary>
	public sealed class ArchLocalTransformProvider : ILocalTransformProvider
	{
		private readonly World world;

		private readonly IEntityManager manager;

		public ArchLocalTransformProvider(
			World world,
			IEntityManager manager)
		{
			this.world = world;
			this.manager = manager ?? throw new ArgumentNullException(nameof(manager));
		}

		public bool TryGetLocalTransform(EntityRef entity, out LocalTransform transform)
		{
			transform = default;

			if (!TryResolveNativeEntity(entity, out Entity nativeEntity))
				return false;

			if (!world.Has<LocalTransformComponent>(nativeEntity))
				return false;

			transform = world.Get<LocalTransformComponent>(nativeEntity).Transform;

			return true;
		}

		public IEnumerable<EntityRef> GetTransformEntities()
		{
			foreach (var reference in manager.AllRefs)
			{
				if (TryResolveNativeEntity(reference, out Entity nativeEntity)
					&& world.Has<LocalTransformComponent>(nativeEntity))
				{
					yield return reference;
				}
			}
		}

		private bool TryResolveNativeEntity(EntityRef entity, out Entity nativeEntity)
		{
			nativeEntity = default;

			if (!manager.TryGetEntity(entity, out IEntityDescriptor descriptor))
				return false;

			if (descriptor.EntityObject is not Entity boxedEntity)
				return false;

			nativeEntity = boxedEntity;

			return true;
		}
	}
}