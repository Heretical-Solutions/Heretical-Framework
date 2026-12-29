using Arch.Core;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// The typed read context handed to an effective-entity template's
	/// execution phase for each qualifying entity. Reads return values and
	/// read-only views: there is no transparent effective reference or span
	/// over mixed shared and local storage, and no writable reference into an
	/// intrinsic table entry. Writes go through the flyweight surface's
	/// controlled accessors, never through this context.
	/// <para>
	/// <see cref="TryGetLocal"/> reads the entity's actual local backend
	/// component. <see cref="TryGetIntrinsic"/> reads the bound shared
	/// record's component, ignoring local deviation and suppression.
	/// <see cref="TryResolveEffective"/> and <see cref="ReadEffectiveReadonly"/>
	/// resolve through the flyweight surface: the local deviation where one
	/// exists, absence where suppressed, and the intrinsic record value
	/// otherwise.
	/// </para>
	/// </summary>
	public sealed class FlyweightTemplateContext
	{
		private readonly ArchECSEntityManager manager;

		private readonly World world;

		private readonly FlyweightEntityAccess access;

		private readonly IIntrinsicRegistry registry;

		internal FlyweightTemplateContext(
			ArchECSEntityManager manager,
			World world,
			FlyweightEntityAccess access,
			IIntrinsicRegistry registry)
		{
			this.manager = manager;
			this.world = world;
			this.access = access;
			this.registry = registry;
		}

		/// <summary>
		/// Reads the entity's actual local backend component. False when the
		/// entity does not resolve, is not alive, or does not carry the
		/// component locally — a bound record's value is never reported here.
		/// </summary>
		public bool TryGetLocal<T>(EntityRef entity, out T value)
		{
			value = default;

			if (!TryResolveNative(entity, out var native))
				return false;

			if (!world.Has<T>(native))
				return false;

			value = world.Get<T>(native);
			return true;
		}

		/// <summary>
		/// Reads the bound shared record's component, ignoring local deviation
		/// and suppression. False when the entity does not resolve, carries no
		/// binding whose record resolves, or the record does not supply the
		/// component type.
		/// </summary>
		public bool TryGetIntrinsic<T>(EntityRef entity, out T value)
		{
			value = default;

			if (!TryResolveNative(entity, out var native))
				return false;

			if (!world.Has<FlyweightBinding>(native))
				return false;

			var binding = world.Get<FlyweightBinding>(native);

			if (!registry.TryResolve(binding.Record, out _))
				return false;

			if (!registry.TryGetComponentId(typeof(T), out var componentId))
				return false;

			return registry.TryGetComponent(binding.Record, componentId, out value);
		}

		/// <summary>
		/// Resolves the effective component through the flyweight surface: the
		/// effective source, value, binding state, and inconsistent-native-state
		/// diagnostic. False when the entity does not resolve; the effective
		/// resolution itself reports absence and suppression honestly through
		/// its result.
		/// </summary>
		public bool TryResolveEffective<T>(EntityRef entity, out FlyweightEffectiveResult<T> result)
		{
			return access.TryResolveEffective(entity, out result);
		}

		/// <summary>
		/// The read-only effective view: the local deviation's storage where a
		/// deviation exists, otherwise the intrinsic record's storage. There is
		/// no writable reference and no transparent span over mixed storage;
		/// writes go through the flyweight surface's controlled accessors.
		/// </summary>
		/// <exception cref="System.InvalidOperationException">
		/// The component has no effective value, or the entity does not resolve.
		/// </exception>
		public ref readonly T ReadEffectiveReadonly<T>(EntityRef entity)
		{
			return ref access.ReadEffectiveReadonly<T>(entity);
		}

		private bool TryResolveNative(EntityRef entity, out Entity native)
		{
			native = default;

			if (!manager.TryGetEntity(entity, out var descriptor))
				return false;

			if (!(descriptor is ArchECSEntityDescriptor ecs) || !ecs.IsAlive)
				return false;

			native = ecs.Entity;
			return true;
		}
	}
}