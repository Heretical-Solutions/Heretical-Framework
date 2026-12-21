using System.Collections.Generic;

using Arch.Core;
using Arch.Core.Extensions;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// Arch backend manager. Owns (or wraps) an Arch World; implements only the
	/// native-entity hooks — registry, refs, pipeline and teardown come from
	/// AEntityManager.
	/// Prototypes: the prototype repository stores IReadOnlyList&lt;object&gt;
	/// component default values.
	/// </summary>
	public class ArchECSEntityManager : AEntityManager
	{
		private readonly World world;

		private readonly bool ownsWorld;

		public ArchECSEntityManager(World world = null, int worldId = 0)
			: base(worldId)
		{
			this.world = world ?? World.Create();
			ownsWorld = world == null;
		}

		public World World => world;

		protected override bool TryCreateNativeEntity(
			SpawnContext context,
			out object nativeEntity,
			out string reason)
		{
			nativeEntity = world.Create();
			reason = null;
			return true;
		}

		protected override void DestroyNativeEntity(object nativeEntity)
		{
			var entity = (Entity)nativeEntity;

			if (world.IsAlive(entity))
				world.Destroy(entity);
		}

		protected override bool QueryIsAlive(object nativeEntity)
		{
			return world.IsAlive((Entity)nativeEntity);
		}

		protected override AEntityDescriptor CreateDescriptor(SpawnContext context)
		{
			var descriptor = new ArchECSEntityDescriptor();
			descriptor.Bind(world, (Entity)context.NativeEntity);
			return descriptor;
		}

		protected override bool TryApplyPrototype(SpawnContext context, out string reason)
		{
			if (context.Request.Prototype == null)
			{
				reason = null;
				return true;
			}

			if (!Prototypes.TryGetPrototype(
				context.Request.Prototype.Value,
				out object prototypeValue)
				|| !(prototypeValue is IReadOnlyList<object> components))
			{
				reason = $"Prototype '{context.Request.Prototype.Value.Id}' not found or not a component list";
				return false;
			}

			var entity = (Entity)context.NativeEntity;

			foreach (var component in components)
			{
				if (component == null)
					continue;

				var componentType = component.GetType();

				if (world.Has(entity, componentType))
				{
					reason = $"Prototype component {componentType.Name} already present";
					return false;
				}

				world.Add(entity, component);
			}

			reason = null;
			return true;
		}

		protected override bool TryApplyCloneSource(SpawnContext context, out string reason)
		{
			if (!TryGetEntity(context.Request.CloneSource.Value, out var sourceDescriptor)
				|| !(sourceDescriptor is ArchECSEntityDescriptor source))
			{
				reason = "Clone source is not a live Arch entity";
				return false;
			}

			var target = (Entity)context.NativeEntity;

			foreach (var archComponentType in source.Entity.GetComponentTypes().Components)
			{
				var componentType = archComponentType.Type;

				if (!source.TryGetComponent(componentType, out var component))
				{
					reason = $"Failed to read component {componentType.Name} from clone source";
					return false;
				}

				world.Add(target, component);
			}

			reason = null;
			return true;
		}

		protected override void OnDisposed()
		{
			if (ownsWorld)
				World.Destroy(world);
		}
	}
}
