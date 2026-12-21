using System;
using System.Collections.Generic;

using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// Recording descriptor wrapper for system-declared writes: reads pass
	/// through to the wrapped manager descriptor, and every successful
	/// component write through the wrapper is recorded on the producing
	/// tracker (added, removed, or changed per the write kind). Failed writes
	/// (component already present, component absent, dead entity) record
	/// nothing — the write result is the recorded truth.
	/// <para>
	/// Use the wrapper within the phase it was obtained: manager descriptors
	/// are pooled and rebindable, so a wrapper must not outlive the entity's
	/// registration. Re-obtain tracked descriptors after structural changes.
	/// </para>
	/// </summary>
	public sealed class TrackedEntityDescriptor : IEntityDescriptor, IEntityWithComponents
	{
		private readonly IEntityDescriptor inner;

		private readonly IEntityWithComponents innerComponents;

		private readonly EntityChangeTracker tracker;

		internal TrackedEntityDescriptor(IEntityDescriptor inner, EntityChangeTracker tracker)
		{
			this.inner = inner;
			this.innerComponents = (IEntityWithComponents)inner;
			this.tracker = tracker;
		}

		/// <summary>Canonical identity of the wrapped entity.</summary>
		public EntityRef Ref => inner.Ref;

		/// <summary>Whether the wrapped entity is alive (backend truth).</summary>
		public bool IsAlive => inner.IsAlive;

		/// <summary>Boxed native entity object of the wrapped entity.</summary>
		public object EntityObject => inner.EntityObject;

		#region Reads (pass-through)

		/// <summary>Whether the wrapped entity carries any component.</summary>
		public bool HasComponents => innerComponents.HasComponents;

		/// <summary>Whether the wrapped entity carries component <typeparamref name="TComponent"/>.</summary>
		public bool HasComponent<TComponent>() => innerComponents.HasComponent<TComponent>();

		/// <summary>Whether the wrapped entity carries <paramref name="componentType"/>.</summary>
		public bool HasComponent(Type componentType) => innerComponents.HasComponent(componentType);

		/// <summary>Reads component <typeparamref name="TComponent"/> of the wrapped entity.</summary>
		public bool TryGetComponent<TComponent>(out TComponent component)
			=> innerComponents.TryGetComponent(out component);

		/// <summary>Reads <paramref name="componentType"/> of the wrapped entity.</summary>
		public bool TryGetComponent(Type componentType, out object component)
			=> innerComponents.TryGetComponent(componentType, out component);

		#endregion

		#region Writes (recorded on success)

		/// <summary>Adds component <typeparamref name="TComponent"/>; records the add on success.</summary>
		public bool TryAddComponent<TComponent>(TComponent component)
		{
			if (!innerComponents.TryAddComponent(component))
				return false;

			tracker.RecordTrackedWrite(Ref, typeof(TComponent), EEntityChangeKind.ComponentAdded);
			return true;
		}

		/// <summary>Adds <paramref name="component"/>; records the add on success.</summary>
		public bool TryAddComponent(Type componentType, object component)
		{
			if (!innerComponents.TryAddComponent(componentType, component))
				return false;

			tracker.RecordTrackedWrite(Ref, componentType, EEntityChangeKind.ComponentAdded);
			return true;
		}

		/// <summary>Removes component <typeparamref name="TComponent"/>; records the removal on success.</summary>
		public bool TryRemoveComponent<TComponent>()
		{
			if (!innerComponents.TryRemoveComponent<TComponent>())
				return false;

			tracker.RecordTrackedWrite(Ref, typeof(TComponent), EEntityChangeKind.ComponentRemoved);
			return true;
		}

		/// <summary>Removes <paramref name="componentType"/>; records the removal on success.</summary>
		public bool TryRemoveComponent(Type componentType)
		{
			if (!innerComponents.TryRemoveComponent(componentType))
				return false;

			tracker.RecordTrackedWrite(Ref, componentType, EEntityChangeKind.ComponentRemoved);
			return true;
		}

		/// <summary>Replaces component <typeparamref name="TComponent"/>; records the change on success.</summary>
		public bool TryReplaceComponent<TComponent>(TComponent component)
		{
			if (!innerComponents.TryReplaceComponent(component))
				return false;

			tracker.RecordTrackedWrite(Ref, typeof(TComponent), EEntityChangeKind.ComponentChanged);
			return true;
		}

		/// <summary>Replaces <paramref name="component"/>; records the change on success.</summary>
		public bool TryReplaceComponent(Type componentType, object component)
		{
			if (!innerComponents.TryReplaceComponent(componentType, component))
				return false;

			tracker.RecordTrackedWrite(Ref, componentType, EEntityChangeKind.ComponentChanged);
			return true;
		}

		#endregion
	}
}