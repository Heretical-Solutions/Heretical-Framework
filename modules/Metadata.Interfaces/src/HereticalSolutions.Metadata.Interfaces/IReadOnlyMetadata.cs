using System;
using System.Collections.Generic;

namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// Read-only view over a type-keyed metadata container.
	/// Keys are <see cref="Type"/> objects (one value per type).
	/// </summary>
	public interface IReadOnlyMetadata
	{
		bool Has<T>();

		bool Has(Type valueType);

		T Get<T>();

		object Get(Type valueType);

		bool TryGet<T>(out T value);

		bool TryGet(Type valueType, out object valueObject);

		IEnumerable<Type> Keys { get; }
	}
}
