using System;
using System.Collections.Generic;

namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// Fluent builder that pre-populates a metadata container from binding
	/// descriptors. Values are allocated up front at build time; no
	/// reflection is used at lease/lookup time.
	/// </summary>
	public sealed class MetadataBuilder
	{
		private readonly List<MetadataBindingDescriptor> descriptors
			= new List<MetadataBindingDescriptor>();

		/// <summary>
		/// Registers a slot: an instance of <typeparamref name="TConcrete"/>
		/// (created via its parameterless constructor) registered under
		/// <typeparamref name="TBinding"/>.
		/// </summary>
		public MetadataBuilder WithSlot<TBinding, TConcrete>()
			where TConcrete : TBinding, new()
		{
			descriptors.Add(
				new MetadataBindingDescriptor
				{
					BindingType = typeof(TBinding),

					ConcreteType = typeof(TConcrete),

					ValueFactory = () => new TConcrete()
				});

			return this;
		}

		/// <summary>
		/// Registers a slot by runtime types: an instance of
		/// <paramref name="concreteType"/> (parameterless constructor)
		/// registered under <paramref name="bindingType"/>. The types are
		/// supplied at runtime instead of as compile-time type arguments.
		/// </summary>
		public MetadataBuilder WithSlotUntyped(Type bindingType, Type concreteType)
		{
			if (bindingType == null)
				throw new ArgumentNullException(nameof(bindingType));

			if (concreteType == null)
				throw new ArgumentNullException(nameof(concreteType));

			if (!bindingType.IsAssignableFrom(concreteType))
			{
				throw new InvalidOperationException(
					$"MetadataBuilder: concrete type {concreteType.FullName} is not assignable to binding type {bindingType.FullName}.");
			}

			descriptors.Add(
				new MetadataBindingDescriptor
				{
					BindingType = bindingType,

					ConcreteType = concreteType,

					ValueFactory = () => Activator.CreateInstance(concreteType)
				});

			return this;
		}

		/// <summary>
		/// Registers a value produced by a factory under
		/// <typeparamref name="TBinding"/>. Because the producing type is not
		/// known here, the descriptor's
		/// <see cref="MetadataBindingDescriptor.ConcreteType"/> is left
		/// <see langword="null"/> for slots registered this way; callers that
		/// need the concrete type must use a type-based overload.
		/// </summary>
		public MetadataBuilder WithSlot<TBinding>(Func<object> valueFactory)
		{
			if (valueFactory == null)
				throw new ArgumentNullException(nameof(valueFactory));

			descriptors.Add(
				new MetadataBindingDescriptor
				{
					BindingType = typeof(TBinding),

					ValueFactory = valueFactory
				});

			return this;
		}

		/// <summary>
		/// Builds the container, allocating every registered value.
		/// Throws <see cref="InvalidOperationException"/> if a produced
		/// value is not assignable to its binding type.
		/// </summary>
		public IMetadata Build(IMetadata target = null)
		{
			var result = target ?? new TypeKeyedMetadata(descriptors.Count);

			foreach (var descriptor in descriptors)
			{
				if (descriptor == null)
					continue;

				object value = descriptor.ValueFactory?.Invoke();

				if (value != null
					&& !descriptor.BindingType.IsInstanceOfType(value))
				{
					throw new InvalidOperationException(
						$"MetadataBuilder: value of type {value.GetType().FullName} is not assignable to binding type {descriptor.BindingType.FullName}.");
				}

				result.Set(descriptor.BindingType, value);
			}

			return result;
		}
	}
}
