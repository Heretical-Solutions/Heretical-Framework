using System;

using System.Collections.Generic;

namespace HereticalSolutions.Entities.Prototypes
{
	/// <summary>
	/// Deep-copy policy for a class-valued prototype default: produces a fresh,
	/// fully independent instance per spawn so spawned entities never alias the
	/// shared prototype default or each other. The copy must be deep over every
	/// mutable member of the source; a shallow copy of mutable members defeats
	/// the policy.
	/// </summary>
	public interface IComponentCopier
	{
		/// <summary>
		/// Build the per-spawn copy of a prototype default value. The result
		/// must have the same component type as the source and be fully
		/// independent of it.
		/// </summary>
		object Copy(object prototypeDefault);
	}

	/// <summary>
	/// Per-component-type default policies for the prototype spawn path.
	/// Declares which class-valued defaults may be promoted shared (types whose
	/// instances are deeply immutable and never mutated after load) and which
	/// require a registered <see cref="IComponentCopier"/> deep-copy policy.
	/// Value-type defaults are copied into backend storage per spawn by the
	/// backend itself and need no policy. Class-valued defaults without a
	/// policy are rejected at spawn time instead of being silently aliased
	/// across spawned entities and the shared prototype list.
	/// </summary>
	public sealed class PrototypeDefaultPolicies
	{
		private readonly HashSet<Type> sharedImmutable = new HashSet<Type>();

		private readonly Dictionary<Type, IComponentCopier> copiers = new Dictionary<Type, IComponentCopier>();

		/// <summary>
		/// Declare a class-valued default type deeply immutable: its instances
		/// are never mutated after load, so the single default instance may be
		/// promoted to every spawn. Declaring a value type, or declaring a type
		/// that already has a policy, is a programmer error.
		/// </summary>
		public void RegisterSharedImmutable(Type componentType)
		{
			if (componentType == null)
				throw new ArgumentNullException(nameof(componentType));

			if (componentType.IsValueType)
				throw new ArgumentException(
					$"Component type '{componentType}' is a value type; value-type defaults are copied per spawn and require no default policy",
					nameof(componentType));

			if (sharedImmutable.Contains(componentType) || copiers.ContainsKey(componentType))
				throw new ArgumentException(
					$"Component type '{componentType}' already has a registered default policy",
					nameof(componentType));

			sharedImmutable.Add(componentType);
		}

		/// <summary>
		/// Declare a class-valued default type <typeparamref name="T"/> deeply
		/// immutable: its instances are never mutated after load, so the single
		/// default instance may be promoted to every spawn.
		/// </summary>
		public void RegisterSharedImmutable<T>()
		{
			RegisterSharedImmutable(typeof(T));
		}

		/// <summary>
		/// Register the deep-copy policy for a class-valued default type: every
		/// spawn receives an independent copy built by the copier. Declaring a
		/// value type, or declaring a type that already has a policy, is a
		/// programmer error.
		/// </summary>
		public void RegisterCopier(Type componentType, IComponentCopier copier)
		{
			if (componentType == null)
				throw new ArgumentNullException(nameof(componentType));

			if (copier == null)
				throw new ArgumentNullException(nameof(copier));

			if (componentType.IsValueType)
				throw new ArgumentException(
					$"Component type '{componentType}' is a value type; value-type defaults are copied per spawn and require no default policy",
					nameof(componentType));

			if (sharedImmutable.Contains(componentType) || copiers.ContainsKey(componentType))
				throw new ArgumentException(
					$"Component type '{componentType}' already has a registered default policy",
					nameof(componentType));

			copiers[componentType] = copier;
		}

		/// <summary>
		/// Register the deep-copy policy for class-valued default type
		/// <typeparamref name="T"/>: every spawn receives an independent copy
		/// built by the copier.
		/// </summary>
		public void RegisterCopier<T>(IComponentCopier copier)
		{
			RegisterCopier(typeof(T), copier);
		}

		/// <summary>
		/// True when the type is declared deeply immutable and its single
		/// default instance may be promoted shared across spawns.
		/// </summary>
		public bool IsSharedImmutable(Type componentType)
		{
			return componentType != null && sharedImmutable.Contains(componentType);
		}

		/// <summary>
		/// Resolve the registered deep-copy policy for a class-valued default
		/// type.
		/// </summary>
		public bool TryGetCopier(Type componentType, out IComponentCopier copier)
		{
			copier = null;
			return componentType != null && copiers.TryGetValue(componentType, out copier);
		}
	}
}