using System;

using System.Collections.Generic;

using Arch.Core;
using Arch.Core.Extensions;

using HereticalSolutions.Entities.Prototypes;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// Arch backend manager. Owns (or wraps) an Arch World; implements only the
	/// native-entity hooks — registry, refs, pipeline and teardown come from
	/// AEntityManager.
	/// Prototypes: the prototype repository stores IReadOnlyList&lt;object&gt;
	/// component default values. Value-type defaults are copied into backend
	/// storage per spawn; class-valued defaults are materialized per spawn
	/// through a registered deep-copy policy or promoted only when their type
	/// is explicitly declared shared immutable, and are otherwise rejected
	/// rather than aliased across spawned entities and the shared prototype
	/// list.
	/// </summary>
	public class ArchECSEntityManager : AEntityManager
	{
		private readonly World world;

		private readonly bool ownsWorld;

		private readonly PrototypeDefaultPolicies defaultPolicies;

		public ArchECSEntityManager(World world = null, int worldId = 0, PrototypeDefaultPolicies defaultPolicies = null)
			: base(worldId)
		{
			this.world = world ?? World.Create();
			ownsWorld = world == null;
			this.defaultPolicies = defaultPolicies;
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

				if (!TryResolveSpawnDefault(component, componentType, out var spawnDefault, out reason))
					return false;

				world.Add(entity, spawnDefault);
			}

			reason = null;
			return true;
		}

		/// <summary>
		/// Resolve the value added for one prototype default component:
		/// value-type defaults are copied into backend storage per spawn by the
		/// backend itself; class-valued defaults are promoted only when their
		/// type is declared shared immutable, otherwise materialized through the
		/// registered deep-copy policy; anything else is rejected rather than
		/// aliased across spawns.
		/// </summary>
		private bool TryResolveSpawnDefault(
			object component,
			Type componentType,
			out object spawnDefault,
			out string reason)
		{
			spawnDefault = null;

			if (componentType.IsValueType)
			{
				spawnDefault = component;
				reason = null;
				return true;
			}

			if (defaultPolicies != null && defaultPolicies.IsSharedImmutable(componentType))
			{
				spawnDefault = component;
				reason = null;
				return true;
			}

			if (defaultPolicies != null && defaultPolicies.TryGetCopier(componentType, out var copier))
			{
				var copy = copier.Copy(component);

				if (copy == null || copy.GetType() != componentType)
				{
					reason = $"Copier for component {componentType.Name} returned null or a mismatched type";
					return false;
				}

				spawnDefault = copy;
				reason = null;
				return true;
			}

			reason =
				$"Prototype component {componentType.Name} is a class-valued default without a registered deep-copy policy or shared-immutable declaration";
			return false;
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
