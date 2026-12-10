using System;

namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// Mutable type-keyed metadata container.
	/// Keys are <see cref="Type"/> objects (one value per type).
	/// </summary>
	public interface IMetadata
		: IReadOnlyMetadata
	{
		bool TryAdd<T>(T value);

		bool TryAdd(Type valueType, object valueObject);

		/// <summary>
		/// Adds the value if absent, overwrites it otherwise.
		/// </summary>
		void Set<T>(T value);

		void Set(Type valueType, object valueObject);

		bool Remove<T>();

		bool Remove(Type valueType);

		void Clear();
	}
}
