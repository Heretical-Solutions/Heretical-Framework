using System;
using System.Collections.Generic;

using Arch.Core;
using Arch.Core.Extensions;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// Arch backend descriptor. Liveness is backend-truth (World.IsAlive),
	/// components map to native Arch APIs; Type-based paths use Arch's own
	/// non-generic object-based overloads (no reflection anywhere).
	/// Component enumeration is exposed only through the debug/tooling interface.
	/// </summary>
	public class ArchECSEntityDescriptor
		: AEntityDescriptor,
		  IEntityDescriptor<Entity>,
		  IEntityWithComponents,
		  IDebuggableEntityDescriptor
	{
		private World world;

		private Entity entity;

		public void Bind(World world, Entity entity)
		{
			this.world = world;
			this.entity = entity;
		}

		public Entity Entity => entity;

		public override object EntityObject => entity;

		public override bool IsAlive => world != null && world.IsAlive(entity);

		public override void Reset()
		{
			base.Reset();
			world = null;
			entity = default;
		}

		#region IReadOnlyEntityWithComponents

		public bool HasComponents => IsAlive && ComponentTypeList().Count > 0;

		private List<Type> ComponentTypeList()
		{
			var signature = entity.GetComponentTypes();
			var result = new List<Type>(signature.Components.Length);

			foreach (var componentType in signature.Components)
				result.Add(componentType.Type);

			return result;
		}

		public bool HasComponent<TComponent>() => world.Has<TComponent>(entity);

		public bool HasComponent(Type componentType) => world.Has(entity, componentType);

		public bool TryGetComponent<TComponent>(out TComponent component)
		{
			if (world.Has<TComponent>(entity))
			{
				component = world.Get<TComponent>(entity);
				return true;
			}

			component = default;
			return false;
		}

		public bool TryGetComponent(Type componentType, out object component)
		{
			component = null;

			if (!world.Has(entity, componentType))
				return false;

			component = world.Get(entity, componentType);
			return true;
		}

		#endregion

		#region IEntityWithComponents

		public bool TryAddComponent<TComponent>(TComponent component)
		{
			if (world.Has<TComponent>(entity))
				return false;

			world.Add(entity, component);
			return true;
		}

		public bool TryAddComponent(Type componentType, object component)
		{
			if (world.Has(entity, componentType))
				return false;

			world.Add(entity, component);
			return true;
		}

		public bool TryRemoveComponent<TComponent>()
		{
			if (!world.Has<TComponent>(entity))
				return false;

			world.Remove<TComponent>(entity);
			return true;
		}

		public bool TryRemoveComponent(Type componentType)
		{
			if (!world.Has(entity, componentType))
				return false;

			world.Remove(entity, componentType);
			return true;
		}

		public bool TryReplaceComponent<TComponent>(TComponent component)
		{
			if (!world.Has<TComponent>(entity))
				return false;

			world.Set(entity, component);
			return true;
		}

		public bool TryReplaceComponent(Type componentType, object component)
		{
			if (!world.Has(entity, componentType))
				return false;

			world.Set(entity, component);
			return true;
		}

		#endregion

		#region IDebuggableEntityDescriptor

		public IEnumerable<Type> AllComponentTypes => ComponentTypeList();

		public IEnumerable<object> AllComponents
		{
			get
			{
				var result = new List<object>();

				foreach (var componentType in ComponentTypeList())
				{
					if (TryGetComponent(componentType, out var component))
						result.Add(component);
				}

				return result;
			}
		}

		#endregion
	}
}
