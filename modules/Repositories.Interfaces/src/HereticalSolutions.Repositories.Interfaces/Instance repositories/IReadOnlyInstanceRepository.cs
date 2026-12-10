using System;
using System.Collections.Generic;

namespace HereticalSolutions.Repositories
{
	/// <summary>
	/// Read-only view of an instance repository: a <see cref="Type"/>-keyed
	/// registry with strongly-typed generic sugar. Keys are
	/// <b>exact types</b> — no interface/base-type resolution here (use the
	/// repository type extensions for that).
	/// </summary>
	/// <remarks>
	/// Values are stored as <see cref="object"/>: value types are boxed on
	/// retrieval paths that go through the <see cref="object"/> surface.
	/// </remarks>
	public interface IReadOnlyInstanceRepository
	{
		/// <summary>
		/// Determines whether the repository contains an instance registered
		/// under <c>typeof(TValue)</c>.
		/// </summary>
		bool Has<TValue>();

		/// <summary>
		/// Determines whether the repository contains an instance registered
		/// under the exact specified type.
		/// </summary>
		bool Has(Type valueType);

		/// <summary>
		/// Gets the instance registered under <c>typeof(TValue)</c>.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The type is not present in the repository.
		/// </exception>
		TValue Get<TValue>();

		/// <summary>
		/// Gets the instance registered under the exact specified type.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The type is not present in the repository.
		/// </exception>
		object Get(Type valueType);

		/// <summary>
		/// Tries to get the instance registered under
		/// <c>typeof(TValue)</c>. Never throws on a missing key.
		/// </summary>
		bool TryGet<TValue>(out TValue value);

		/// <summary>
		/// Tries to get the instance registered under the exact specified
		/// type. Never throws on a missing key.
		/// </summary>
		bool TryGet(Type valueType, out object valueObject);

		/// <summary>
		/// Gets the instance registered under the exact specified type.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The type is not present in the repository.
		/// </exception>
		object this[Type valueType] { get; }

		/// <summary>
		/// The number of registered instances.
		/// </summary>
		int Count { get; }

		/// <summary>
		/// Lazy live view of the registered (exact) types.
		/// </summary>
		IEnumerable<Type> Keys { get; }

		/// <summary>
		/// Lazy live view of the registered instances.
		/// </summary>
		IEnumerable<object> Values { get; }
	}
}
