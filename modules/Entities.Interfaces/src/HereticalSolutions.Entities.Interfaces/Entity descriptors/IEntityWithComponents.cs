using System;
using System.Collections.Generic;

namespace HereticalSolutions.Entities
{
	public interface IReadOnlyEntityWithComponents
	{
		bool HasComponents { get; }

		bool HasComponent<TComponent>();

		bool HasComponent(Type componentType);

		bool TryGetComponent<TComponent>(out TComponent component);

		bool TryGetComponent(Type componentType, out object component);
	}

	public interface IEntityWithComponents : IReadOnlyEntityWithComponents
	{
		bool TryAddComponent<TComponent>(TComponent component);

		bool TryAddComponent(Type componentType, object component);

		bool TryRemoveComponent<TComponent>();

		bool TryRemoveComponent(Type componentType);

		bool TryReplaceComponent<TComponent>(TComponent component);

		bool TryReplaceComponent(Type componentType, object component);
	}

	/// <summary>
	/// Explicit debug/tooling surface: component enumeration is scoped here so
	/// hot paths never pay for it and debug windows need no downcasts.
	/// </summary>
	public interface IDebuggableEntityDescriptor
	{
		IEnumerable<Type> AllComponentTypes { get; }

		IEnumerable<object> AllComponents { get; }
	}
}
